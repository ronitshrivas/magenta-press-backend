using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Email;

namespace MagentaPress.Services;

public interface IAdjustmentService
{
    // ----- Admin -----
    Task<OrderSummaryDto> GetSummaryAsync(string orderId, CancellationToken ct = default);
    Task<AdjustmentDto> CreateAsync(string actor, string orderId, CreateAdjustmentRequest req, CancellationToken ct = default);
    Task<AdjustmentDto> CancelAsync(string actor, string orderId, string adjustmentId, CancellationToken ct = default);
    Task<AdjustmentDto> ResendPaymentRequestAsync(string actor, string orderId, string adjustmentId, CancellationToken ct = default);

    // ----- Customer / public -----
    /// <summary>Begin paying an order's outstanding balance. One of userId (authenticated owner)
    /// or token (from the emailed link) must identify the order.</summary>
    Task<OutstandingPaymentDto> StartOutstandingPaymentAsync(string? userId, string? orderId, string? token, CancellationToken ct = default);

    /// <summary>Public, read-only view of an adjustment resolved by its secure token, so the
    /// payment page can show what is owed without the customer being logged in.</summary>
    Task<AdjustmentDto> GetByTokenAsync(string token, CancellationToken ct = default);
}

/// <summary>
/// Shipping-adjustment and outstanding-balance payments for international orders. Every amount is
/// in the order's own currency and minor units. The original payment is never mutated — each
/// adjustment and each payment is an append-only record — so the order's financial history is
/// fully reconstructable (spec §8).
/// </summary>
public class AdjustmentService : IAdjustmentService
{
    private readonly AppDbContext _db;
    private readonly IPaymentProvider _payments;
    private readonly IAuditService _audit;
    private readonly IEmailSender _email;
    private readonly AdjustmentOptions _opt;
    private readonly ILogger<AdjustmentService> _log;

    public AdjustmentService(
        AppDbContext db, IPaymentProvider payments, IAuditService audit,
        IEmailSender email, IOptions<AdjustmentOptions> opt, ILogger<AdjustmentService> log)
    {
        _db = db; _payments = payments; _audit = audit; _email = email; _opt = opt.Value; _log = log;
    }

    // -------------------------------------------------------------------------
    // Admin: create an adjustment
    // -------------------------------------------------------------------------
    public async Task<AdjustmentDto> CreateAsync(string actor, string orderId, CreateAdjustmentRequest req, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var order = await _db.Orders
                .Include(o => o.Adjustments)
                .Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct)
                ?? throw AppException.NotFound("Order not found.");

            if (order.Status is OrderStatus.Cancelled)
                throw AppException.Conflict("ORDER_CANCELLED", "Cannot adjust a cancelled order.");
            if (order.Status is OrderStatus.Shipped or OrderStatus.Delivered)
                throw AppException.Conflict("ALREADY_DISPATCHED", "Cannot adjust an order that has already shipped.");
            // The initial payment must be settled before raising an adjustment on top of it.
            if (order.PaymentStatus != PaymentStatus.Succeeded)
                throw AppException.Conflict("INITIAL_UNPAID", "The initial order payment must be completed first.");

            var amount = req.ActualShippingMinor - req.OriginalShippingMinor;

            var adj = new OrderAdjustment
            {
                OrderId = order.Id,
                Currency = order.Currency,
                OriginalShippingMinor = req.OriginalShippingMinor,
                ActualShippingMinor = req.ActualShippingMinor,
                AmountMinor = amount,
                Reason = req.Reason.Trim(),
                AdminRemarks = string.IsNullOrWhiteSpace(req.AdminRemarks) ? null : req.AdminRemarks!.Trim(),
                CreatedBy = actor
            };

            if (amount > 0)
            {
                // Customer owes more: generate a secure payment token and move the order into the
                // awaiting-adjustment-payment state so dispatch is blocked until it is settled.
                adj.Status = AdjustmentStatus.Pending;
                adj.PaymentToken = NewToken();

                if (order.Status is OrderStatus.Confirmed or OrderStatus.Processing or OrderStatus.ReadyForDispatch)
                {
                    order.StatusHistory.Add(new OrderStatusHistory { From = order.Status, To = OrderStatus.AwaitingAdjustmentPayment, Actor = actor });
                    order.Status = OrderStatus.AwaitingAdjustmentPayment;
                }
            }
            else if (amount < 0)
            {
                // Actual shipping was lower: issue a refund record for the difference (spec §8).
                adj.Status = AdjustmentStatus.Refunded;
                adj.SettledAt = DateTime.UtcNow;
                _db.OrderRefunds.Add(new OrderRefund
                {
                    OrderId = order.Id,
                    AdjustmentId = adj.Id,
                    AmountMinor = -amount, // store refunds as positive
                    Currency = order.Currency,
                    Reason = $"Shipping overcharge refund: {adj.Reason}",
                    Provider = "manual",
                    CreatedBy = actor
                });
            }
            else
            {
                // No money changes hands; record it for the audit trail only.
                adj.Status = AdjustmentStatus.Paid;
                adj.SettledAt = DateTime.UtcNow;
            }

            _db.OrderAdjustments.Add(adj);
            order.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _audit.WriteAsync(actor, "order.adjustment.created", $"orders/{order.Id}",
                new { adjustmentId = adj.Id, amountMinor = amount, currency = order.Currency, status = adj.Status.ToString() }, ct);

            // Email the secure payment link when money is owed and the admin asked for it.
            if (amount > 0 && req.SendPaymentRequest)
                await SendPaymentRequestEmailAsync(order, adj, ct);

            return ToDto(adj);
        });
    }

    public async Task<AdjustmentDto> CancelAsync(string actor, string orderId, string adjustmentId, CancellationToken ct = default)
    {
        var adj = await _db.OrderAdjustments.Include(a => a.Order)
            .FirstOrDefaultAsync(a => a.Id == adjustmentId && a.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Adjustment not found.");
        if (adj.Status != AdjustmentStatus.Pending)
            throw AppException.Conflict("NOT_CANCELLABLE", "Only a pending adjustment can be cancelled.");

        adj.Status = AdjustmentStatus.Cancelled;
        adj.PaymentToken = null;

        // If nothing else is outstanding, release the order back to ready-for-dispatch.
        await ReconcileOrderStatusAsync(adj.OrderId, actor, ct);

        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "order.adjustment.cancelled", $"orders/{orderId}", new { adjustmentId }, ct);
        return ToDto(adj);
    }

    public async Task<AdjustmentDto> ResendPaymentRequestAsync(string actor, string orderId, string adjustmentId, CancellationToken ct = default)
    {
        var adj = await _db.OrderAdjustments.Include(a => a.Order)
            .FirstOrDefaultAsync(a => a.Id == adjustmentId && a.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Adjustment not found.");
        if (adj.Status != AdjustmentStatus.Pending || adj.AmountMinor <= 0)
            throw AppException.Conflict("NOTHING_DUE", "This adjustment has no outstanding amount to collect.");

        adj.PaymentToken ??= NewToken();
        await _db.SaveChangesAsync(ct);
        await SendPaymentRequestEmailAsync(adj.Order!, adj, ct);
        await _audit.WriteAsync(actor, "order.adjustment.payment_request_resent", $"orders/{orderId}", new { adjustmentId }, ct);
        return ToDto(adj);
    }

    // -------------------------------------------------------------------------
    // Admin: order financial summary (spec §9)
    // -------------------------------------------------------------------------
    public async Task<OrderSummaryDto> GetSummaryAsync(string orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking()
            .Include(o => o.Adjustments)
            .Include(o => o.Payments)
            .Include(o => o.Refunds)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw AppException.NotFound("Order not found.");
        return BuildSummary(order);
    }

    internal static OrderSummaryDto BuildSummary(Order order)
    {
        var originalTotal = order.OriginalTotalMinor == 0 ? order.TotalMinor : order.OriginalTotalMinor;

        // Only non-cancelled adjustments count toward what is owed.
        var liveAdjustments = order.Adjustments.Where(a => a.Status != AdjustmentStatus.Cancelled).ToList();
        var totalAdjustments = liveAdjustments.Sum(a => a.AmountMinor);
        var revisedTotal = originalTotal + totalAdjustments;

        var paymentsReceived = order.Payments
            .Where(p => p.Status == PaymentRecordStatus.Succeeded)
            .Sum(p => p.AmountMinor);
        var totalRefunds = order.Refunds.Sum(r => r.AmountMinor);

        // Outstanding = what is owed minus what has been collected, net of refunds. Never negative:
        // an over-refund or lower-actual case shows as zero outstanding (the refund is tracked
        // separately in TotalRefundsMinor).
        var outstanding = Math.Max(0, revisedTotal - paymentsReceived - totalRefunds);

        return new OrderSummaryDto
        {
            OrderId = order.Id,
            Currency = order.Currency,
            OriginalTotalMinor = originalTotal,
            TotalAdjustmentsMinor = totalAdjustments,
            RevisedTotalMinor = revisedTotal,
            TotalPaymentsReceivedMinor = paymentsReceived,
            TotalRefundsMinor = totalRefunds,
            OutstandingMinor = outstanding,
            FulfilmentStatus = order.Status,
            CanDispatch = outstanding == 0 && order.Status is not (OrderStatus.Cancelled or OrderStatus.PaymentPending),
            Adjustments = liveAdjustments.OrderBy(a => a.CreatedAt).Select(ToDto).ToList(),
            Payments = order.Payments.OrderBy(p => p.CreatedAt).Select(ToPaymentDto).ToList(),
            Refunds = order.Refunds.OrderBy(r => r.CreatedAt).Select(ToRefundDto).ToList()
        };
    }

    // -------------------------------------------------------------------------
    // Customer / public: start an outstanding-balance payment (spec §5)
    // -------------------------------------------------------------------------
    public async Task<OutstandingPaymentDto> StartOutstandingPaymentAsync(string? userId, string? orderId, string? token, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            Order order;
            if (!string.IsNullOrWhiteSpace(token))
            {
                var adj = await _db.OrderAdjustments.FirstOrDefaultAsync(a => a.PaymentToken == token, ct)
                    ?? throw AppException.NotFound("This payment link is invalid or has already been used.");
                order = await LoadOrderWithLedger(adj.OrderId, ct);
            }
            else if (!string.IsNullOrWhiteSpace(orderId))
            {
                order = await LoadOrderWithLedger(orderId!, ct);
                if (!string.IsNullOrWhiteSpace(userId) && order.UserId != userId)
                    throw AppException.Forbidden("This order does not belong to you.");
            }
            else
            {
                throw AppException.BadRequest("An order id or a payment token is required.");
            }

            var summary = BuildSummary(order);
            if (summary.OutstandingMinor <= 0)
                throw AppException.Conflict("NOTHING_DUE", "This order has no outstanding balance.");

            // Reuse a still-pending payment row for the same amount instead of creating duplicates,
            // so repeated clicks on "Pay outstanding" don't spawn multiple gateway orders.
            var pending = order.Payments.FirstOrDefault(p =>
                p.Kind == PaymentKind.Adjustment &&
                p.Status == PaymentRecordStatus.Pending &&
                p.AmountMinor == summary.OutstandingMinor);

            if (pending is not null && pending.Provider == _payments.Name && !string.IsNullOrEmpty(pending.ProviderRef))
            {
                await tx.CommitAsync(ct);
                return new OutstandingPaymentDto
                {
                    OrderId = order.Id, PaymentId = pending.Id, AmountMinor = pending.AmountMinor,
                    Currency = pending.Currency, Provider = pending.Provider, ProviderRef = pending.ProviderRef,
                    Settled = false
                };
            }

            // The adjustment this payment settles (the most recent pending one), for linkage.
            var targetAdj = order.Adjustments
                .Where(a => a.Status == AdjustmentStatus.Pending && a.AmountMinor > 0)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefault();

            var payment = new OrderPayment
            {
                OrderId = order.Id,
                AdjustmentId = targetAdj?.Id,
                Kind = PaymentKind.Adjustment,
                AmountMinor = summary.OutstandingMinor,
                Currency = order.Currency,
                Status = PaymentRecordStatus.Pending,
                Provider = _payments.Name
            };

            var result = await _payments.ChargeAmountAsync(order, payment.AmountMinor, order.Currency, payment.Id, ct);
            payment.Provider = result.Provider;
            payment.ProviderRef = result.Reference;

            var settledNow = result.Status == PaymentStatus.Succeeded;
            if (settledNow)
            {
                payment.Status = PaymentRecordStatus.Succeeded;
                payment.CapturedAt = DateTime.UtcNow;
            }

            // Add to the order's navigation collection so EF tracks it AND so the settlement check
            // below sees this payment when it recomputes the outstanding balance.
            order.Payments.Add(payment);

            if (settledNow)
                ApplyAdjustmentSettlement(order, "system");

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _audit.WriteAsync(string.IsNullOrWhiteSpace(userId) ? "customer" : userId,
                "order.outstanding.payment_started", $"orders/{order.Id}",
                new { paymentId = payment.Id, amountMinor = payment.AmountMinor, settled = settledNow }, ct);

            return new OutstandingPaymentDto
            {
                OrderId = order.Id, PaymentId = payment.Id, AmountMinor = payment.AmountMinor,
                Currency = payment.Currency, Provider = payment.Provider, ProviderRef = payment.ProviderRef,
                Settled = settledNow
            };
        });
    }

    public async Task<AdjustmentDto> GetByTokenAsync(string token, CancellationToken ct = default)
    {
        var adj = await _db.OrderAdjustments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.PaymentToken == token, ct)
            ?? throw AppException.NotFound("This payment link is invalid or has already been used.");
        return ToDto(adj);
    }

    // -------------------------------------------------------------------------
    // Settlement applied here and by the webhook when an adjustment payment captures.
    // -------------------------------------------------------------------------

    /// <summary>
    /// Mark pending adjustments on an order as paid once the outstanding balance is covered, and
    /// move the order from awaiting-adjustment-payment to ready-for-dispatch. Caller supplies a
    /// tracked order whose Payments/Adjustments are loaded. Does not save.
    /// </summary>
    internal static void ApplyAdjustmentSettlement(Order order, string actor)
    {
        var summary = BuildSummary(order);
        if (summary.OutstandingMinor > 0) return; // still partly unpaid

        foreach (var adj in order.Adjustments.Where(a => a.Status == AdjustmentStatus.Pending && a.AmountMinor > 0))
        {
            adj.Status = AdjustmentStatus.Paid;
            adj.SettledAt = DateTime.UtcNow;
            adj.PaymentToken = null;
        }

        if (order.Status == OrderStatus.AwaitingAdjustmentPayment)
        {
            order.StatusHistory.Add(new OrderStatusHistory { From = order.Status, To = OrderStatus.ReadyForDispatch, Actor = actor });
            order.Status = OrderStatus.ReadyForDispatch;
        }
        order.UpdatedAt = DateTime.UtcNow;
    }

    private async Task ReconcileOrderStatusAsync(string orderId, string actor, CancellationToken ct)
    {
        var order = await LoadOrderWithLedger(orderId, ct);
        var summary = BuildSummary(order);
        if (summary.OutstandingMinor == 0 && order.Status == OrderStatus.AwaitingAdjustmentPayment)
        {
            order.StatusHistory.Add(new OrderStatusHistory { From = order.Status, To = OrderStatus.ReadyForDispatch, Actor = actor });
            order.Status = OrderStatus.ReadyForDispatch;
            order.UpdatedAt = DateTime.UtcNow;
        }
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------
    private async Task<Order> LoadOrderWithLedger(string orderId, CancellationToken ct)
        => await _db.Orders
            .Include(o => o.Adjustments)
            .Include(o => o.Payments)
            .Include(o => o.Refunds)
            .Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw AppException.NotFound("Order not found.");

    private async Task SendPaymentRequestEmailAsync(Order order, OrderAdjustment adj, CancellationToken ct)
    {
        var link = $"{_opt.PaymentBaseUrl.TrimEnd('/')}/orders/pay?token={adj.PaymentToken}";
        var amount = FormatMoney(adj.AmountMinor, order.Currency);
        var subject = $"Action needed: shipping adjustment for your Magenta Press order";
        var html =
            $"<p>Dear Reader,</p>" +
            $"<p>After verifying the shipping cost for your Magenta Press order <strong>{order.Id}</strong>, " +
            $"an additional amount of <strong>{amount}</strong> is required to complete dispatch.</p>" +
            $"<p><strong>Reason:</strong> {System.Net.WebUtility.HtmlEncode(adj.Reason)}</p>" +
            $"<p>Please settle the outstanding balance using the secure link below:</p>" +
            $"<p><a href=\"{link}\">Pay outstanding balance ({amount})</a></p>" +
            $"<p>Your order will be dispatched as soon as this payment is received.</p>" +
            $"<p>Thank you for shopping with Magenta Press.</p>";

        await _email.SendAsync(order.Email, subject, html, ct);
        _log.LogInformation("Adjustment payment request emailed for order {OrderId}, adjustment {AdjId}", order.Id, adj.Id);
    }

    private static string NewToken()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static string FormatMoney(int minor, string currency)
    {
        var major = minor / 100m;
        var symbol = currency.ToUpperInvariant() switch { "USD" => "$", "INR" => "₹", _ => "" };
        return $"{symbol}{major:0.00} {currency.ToUpperInvariant()}";
    }

    internal static AdjustmentDto ToDto(OrderAdjustment a) => new()
    {
        Id = a.Id, OrderId = a.OrderId, Currency = a.Currency,
        OriginalShippingMinor = a.OriginalShippingMinor, ActualShippingMinor = a.ActualShippingMinor,
        AmountMinor = a.AmountMinor, Reason = a.Reason, AdminRemarks = a.AdminRemarks,
        Status = a.Status, CreatedAt = a.CreatedAt, SettledAt = a.SettledAt
    };

    internal static PaymentRecordDto ToPaymentDto(OrderPayment p) => new()
    {
        Id = p.Id, AdjustmentId = p.AdjustmentId, Kind = p.Kind, AmountMinor = p.AmountMinor,
        Currency = p.Currency, Status = p.Status, Provider = p.Provider,
        CreatedAt = p.CreatedAt, CapturedAt = p.CapturedAt
    };

    internal static RefundDto ToRefundDto(OrderRefund r) => new()
    {
        Id = r.Id, AdjustmentId = r.AdjustmentId, AmountMinor = r.AmountMinor,
        Currency = r.Currency, Reason = r.Reason, CreatedAt = r.CreatedAt
    };
}

/// <summary>Options for the adjustment feature (bound from the "Adjustments" config section).</summary>
public class AdjustmentOptions
{
    public const string SectionName = "Adjustments";
    /// <summary>Public storefront base URL used to build the secure payment link in emails.</summary>
    public string PaymentBaseUrl { get; set; } = "http://localhost:3000";
}
