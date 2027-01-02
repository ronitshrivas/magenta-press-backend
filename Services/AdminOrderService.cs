using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Admin;
using MagentaPress.Dtos.Commerce;
using Microsoft.Extensions.Options;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Email;

namespace MagentaPress.Services;

public interface IAdminOrderService
{
    Task<IReadOnlyList<OrderDto>> ListAsync(string? status, int limit, CancellationToken ct = default);
    Task<OrderDto> GetAsync(string id, CancellationToken ct = default);
    Task<OrderDto> PatchAsync(string actor, string id, AdminOrderPatchRequest patch, CancellationToken ct = default);

    /// <summary>
    /// Permanently delete an order and its child rows (items, status history, adjustments,
    /// payments, refunds cascade). Refused for orders that have been paid, so financial history
    /// is never lost. Restores any reserved stock before deleting.
    /// </summary>
    Task DeleteAsync(string actor, string id, CancellationToken ct = default);
}

/// <summary>
/// Admin order management. Enforces the same status-transition rules as the storefront, blocks
/// confirming an unpaid order, and restores reserved stock when an order is cancelled — all in
/// one transaction, with an append-only status history and an audit record.
/// </summary>
public class AdminOrderService : IAdminOrderService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IEmailSender _email;
    private readonly AdjustmentOptions _opt;
    private readonly ILogger<AdminOrderService> _log;
    public AdminOrderService(AppDbContext db, IAuditService audit, IEmailSender email,
        IOptions<AdjustmentOptions> opt, ILogger<AdminOrderService> log)
    { _db = db; _audit = audit; _email = email; _opt = opt.Value; _log = log; }

    public async Task<IReadOnlyList<OrderDto>> ListAsync(string? status, int limit, CancellationToken ct = default)
    {
        var query = _db.Orders.AsNoTracking().Include(o => o.Items).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(Pascal(status), true, out var st))
            query = query.Where(o => o.Status == st);
        var orders = await query.OrderByDescending(o => o.CreatedAt).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
        return orders.Select(OrderService.ToDto).ToList();
    }

    public async Task<OrderDto> GetAsync(string id, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw AppException.NotFound("Order not found.");
        return OrderService.ToDto(order);
    }

    public async Task<OrderDto> PatchAsync(string actor, string id, AdminOrderPatchRequest patch, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var shippedNow = false;
            var deliveredNow = false;
            var cancelledNow = false;

            var order = await _db.Orders.Include(o => o.Items)
                .Include(o => o.Adjustments)
                .Include(o => o.Payments)
                .Include(o => o.Refunds)
                .FirstOrDefaultAsync(o => o.Id == id, ct)
                ?? throw AppException.NotFound("Order not found.");

            var next = patch.Status;
            if (next is OrderStatus to)
            {
                if (!CommerceRules.CanTransitionOrder(order.Status, to))
                    throw AppException.Conflict("INVALID_TRANSITION", $"Cannot move an order from {order.Status} to {to}.");
                if (to == OrderStatus.Confirmed && order.PaymentStatus != PaymentStatus.Succeeded)
                    throw AppException.Conflict("PAYMENT_REQUIRED", "Payment must succeed before confirming the order.");

                // Fulfilment gate (spec §6): an order with an unpaid outstanding balance cannot be
                // marked ready-for-dispatch or shipped. The customer must settle the adjustment first.
                if (to is OrderStatus.ReadyForDispatch or OrderStatus.Shipped)
                {
                    var summary = AdjustmentService.BuildSummary(order);
                    if (summary.OutstandingMinor > 0)
                        throw AppException.Conflict("OUTSTANDING_BALANCE",
                            "Cannot dispatch: the order has an unpaid shipping adjustment. The outstanding balance must be settled first.");
                }

                // Restore reserved stock on cancellation.
                if (to == OrderStatus.Cancelled && order.InventoryReserved)
                {
                    foreach (var item in order.Items)
                    {
                        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == item.BookId, ct);
                        if (book is { TrackInventory: true })
                        {
                            book.Stock = (book.Stock ?? 0) + item.Quantity;
                            _db.InventoryLogs.Add(new InventoryLog
                            {
                                BookId = item.BookId, Delta = item.Quantity, Reason = "admin_cancellation",
                                OrderId = order.Id, Actor = actor
                            });
                        }
                    }
                    order.InventoryReserved = false;
                }

                if (to == OrderStatus.Shipped) shippedNow = true;
                if (to == OrderStatus.Delivered) deliveredNow = true;
                if (to == OrderStatus.Cancelled) cancelledNow = true;
                order.StatusHistory.Add(new OrderStatusHistory { From = order.Status, To = to, Actor = actor });
                order.Status = to;
            }

            if (patch.TrackingCode is not null) order.TrackingCode = patch.TrackingCode;
            if (patch.CancellationStatus is not null) order.CancellationStatus = patch.CancellationStatus;
            if (patch.ReturnStatus is not null) order.ReturnStatus = patch.ReturnStatus;
            order.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _audit.WriteAsync(actor, "order.updated", $"orders/{order.Id}",
                new { fields = string.Join(",", ChangedFields(patch)) }, ct);

            // Notify the customer of shipment / delivery / cancellation (best-effort; never fails the update).
            try
            {
                var orderUrl = $"{_opt.PaymentBaseUrl.TrimEnd('/')}/orders/{order.Id}";
                if (shippedNow)
                {
                    var tracking = order.TrackingCode ?? "";
                    var trackingUrl = tracking.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? tracking : "";
                    var trackingNumber = trackingUrl.Length > 0 ? "See tracking link" : tracking;
                    var (subject, html) = EmailTemplates.OrderShipped(
                        order.Address.FullName, order.Id, "Courier", trackingNumber, trackingUrl);
                    await _email.SendAsync(order.Email, subject, html, ct);
                }
                else if (deliveredNow)
                {
                    var (subject, html) = EmailTemplates.OrderDelivered(order.Address.FullName, order.Id, orderUrl);
                    await _email.SendAsync(order.Email, subject, html, ct);
                }
                else if (cancelledNow)
                {
                    var refundNote = order.PaymentStatus == PaymentStatus.Succeeded
                        ? "Any payment will be refunded to your original payment method."
                        : "No charge was taken.";
                    var (subject, html) = EmailTemplates.OrderCancelled(
                        order.Address.FullName, order.Id, order.TotalMinor, order.Currency, orderUrl, refundNote);
                    await _email.SendAsync(order.Email, subject, html, ct);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Order status email failed for order {OrderId} (non-fatal).", order.Id);
            }

            return OrderService.ToDto(order);
        });
    }

    private static IEnumerable<string> ChangedFields(AdminOrderPatchRequest p)
    {
        if (p.Status is not null) yield return "status";
        if (p.TrackingCode is not null) yield return "trackingCode";
        if (p.CancellationStatus is not null) yield return "cancellationStatus";
        if (p.ReturnStatus is not null) yield return "returnStatus";
    }

    private static string Pascal(string v) => string.IsNullOrEmpty(v) ? v :
        string.Concat(v.Split('_', '-').Select(p => p.Length == 0 ? p : char.ToUpper(p[0]) + p[1..]));

    public async Task DeleteAsync(string actor, string id, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var order = await _db.Orders
                .Include(o => o.Items)
                .Include(o => o.Payments)
                .Include(o => o.Refunds)
                .FirstOrDefaultAsync(o => o.Id == id, ct)
                ?? throw AppException.NotFound("Order not found.");

            // Protect financial history: never hard-delete an order that carries money records.
            if (order.PaymentStatus == PaymentStatus.Succeeded
                || order.Payments.Count > 0
                || order.Refunds.Count > 0)
            {
                throw AppException.Conflict("ORDER_PAID",
                    "This order has payment records and cannot be deleted. Cancel it instead.");
            }

            // Return any stock that was reserved for this order so it isn't silently lost.
            if (order.InventoryReserved)
            {
                foreach (var item in order.Items)
                {
                    var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == item.BookId, ct);
                    if (book is { TrackInventory: true })
                        book.Stock = (book.Stock ?? 0) + item.Quantity;
                }
            }

            _db.Orders.Remove(order); // children cascade (items, status history, adjustments, payments, refunds)
            await _db.SaveChangesAsync(ct);

            await _audit.WriteAsync(actor, "order.deleted", $"orders/{order.Id}",
                new { order.Id, order.Email, order.TotalMinor, order.Currency, order.Status });

            await tx.CommitAsync(ct);
        });
    }
}
