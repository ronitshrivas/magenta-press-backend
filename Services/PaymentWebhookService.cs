using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public record WebhookOutcome(bool Processed, string Detail);

public interface IPaymentWebhookService
{
    /// <summary>
    /// Verify a Razorpay webhook signature, de-duplicate the event, and apply its effect to the
    /// matching order. <paramref name="rawBody"/> must be the exact bytes received (signature is
    /// computed over the raw payload). Returns an outcome; never throws for an already-seen event.
    /// </summary>
    Task<WebhookOutcome> HandleRazorpayAsync(string rawBody, string? signature, string? eventId, CancellationToken ct = default);

    /// <summary>
    /// Handle a CCAvenue redirect callback: decrypt encResp, match the order/adjustment by order_id,
    /// and confirm it when order_status is "Success". Returns an outcome describing what happened.
    /// </summary>
    Task<CcavenueCallbackResult> HandleCcavenueCallbackAsync(string encResp, CancellationToken ct = default);
}

/// <summary>Outcome of a CCAvenue callback: whether it succeeded, the order it matched, and the raw status.</summary>
public record CcavenueCallbackResult(bool Success, string? OrderId, string OrderStatus, string Detail);

/// <summary>
/// Confirms (or fails/refunds) orders from verified Razorpay webhook events. Signature
/// verification and idempotency happen here so the controller stays a thin, anonymous endpoint.
/// </summary>
public class PaymentWebhookService : IPaymentWebhookService
{
    private readonly AppDbContext _db;
    private readonly PaymentOptions _options;
    private readonly IAuditService _audit;
    private readonly ILogger<PaymentWebhookService> _log;

    private readonly ICcavenueService _ccavenue;

    public PaymentWebhookService(
        AppDbContext db,
        IOptions<PaymentOptions> options,
        IAuditService audit,
        ICcavenueService ccavenue,
        ILogger<PaymentWebhookService> log)
    {
        _db = db;
        _options = options.Value;
        _audit = audit;
        _ccavenue = ccavenue;
        _log = log;
    }

    public async Task<WebhookOutcome> HandleRazorpayAsync(string rawBody, string? signature, string? eventId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.RazorpayWebhookSecret))
            throw AppException.Validation("Webhook handling is not configured.");

        // 1) Verify the signature over the exact raw body.
        if (string.IsNullOrEmpty(signature) || !VerifySignature(rawBody, signature, _options.RazorpayWebhookSecret))
            throw AppException.Forbidden("Invalid webhook signature.");

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var eventType = root.TryGetProperty("event", out var evtEl) ? evtEl.GetString() ?? "" : "";

        // 2) Idempotency: use the provider event id (header) or a stable fallback derived from the body.
        var dedupeId = !string.IsNullOrEmpty(eventId) ? eventId! : StableId(rawBody);
        var already = await _db.PaymentEvents
            .AsNoTracking()
            .AnyAsync(e => e.Provider == "razorpay" && e.EventId == dedupeId, ct);
        if (already)
            return new WebhookOutcome(false, "duplicate");

        // 3) Find the Razorpay order id inside the payment/refund entity, then our order by reference.
        var razorpayOrderId = ExtractRazorpayOrderId(root);
        Order? order = null;
        OrderPayment? adjustmentPayment = null;
        if (!string.IsNullOrEmpty(razorpayOrderId))
        {
            // The reference may belong to the initial order payment (stored on the order) or to an
            // adjustment payment (stored as an OrderPayment row). Try the order first, then the
            // payment ledger — loading the full order so an adjustment settlement can be applied.
            order = await _db.Orders.Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.PaymentProvider == "razorpay" && o.PaymentReference == razorpayOrderId, ct);

            adjustmentPayment = await _db.OrderPayments
                .FirstOrDefaultAsync(p => p.Provider == "razorpay" && p.ProviderRef == razorpayOrderId, ct);

            if (order is null && adjustmentPayment is not null)
                order = await LoadFullOrder(adjustmentPayment.OrderId, ct);
            else if (order is not null && adjustmentPayment is not null)
                // Ensure the ledger-bearing version is tracked for settlement.
                order = await LoadFullOrder(order.Id, ct);
        }

        // 4) Apply the effect (only ever forward transitions; never downgrade a succeeded order).
        bool applied;
        if (adjustmentPayment is not null && order is not null)
            applied = ApplyAdjustmentEvent(order, adjustmentPayment, eventType);
        else
            applied = order is not null && ApplyEvent(order, eventType);

        // 5) Record the event so retries are ignored, even if it matched no order.
        _db.PaymentEvents.Add(new PaymentEvent
        {
            Provider = "razorpay",
            EventId = dedupeId,
            EventType = eventType,
            OrderId = order?.Id
        });
        await _db.SaveChangesAsync(ct);

        if (applied && order is not null)
            await _audit.WriteAsync("system", $"payment.{eventType}", $"orders/{order.Id}",
                new { order.PaymentStatus, order.Status }, ct);

        return new WebhookOutcome(applied, applied ? "applied" : (order is null ? "no_matching_order" : "ignored"));
    }

    public async Task<CcavenueCallbackResult> HandleCcavenueCallbackAsync(string encResp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(encResp))
            return new CcavenueCallbackResult(false, null, "", "empty_response");

        // Decrypt and parse the CCAvenue response.
        var decrypted = _ccavenue.Decrypt(encResp);
        var fields = _ccavenue.ParseResponse(decrypted);
        var ourOrderId = fields.TryGetValue("order_id", out var oid) ? oid : null;
        var status = fields.TryGetValue("order_status", out var st) ? st : "";
        var trackingId = fields.TryGetValue("tracking_id", out var tid) ? tid : null;

        if (string.IsNullOrWhiteSpace(ourOrderId))
            return new CcavenueCallbackResult(false, null, status, "no_order_id");

        // Idempotency: record this callback once (keyed by tracking id, else order id + status).
        var dedupeId = !string.IsNullOrWhiteSpace(trackingId) ? trackingId! : $"{ourOrderId}:{status}";
        var already = await _db.PaymentEvents.AsNoTracking()
            .AnyAsync(e => e.Provider == "ccavenue" && e.EventId == dedupeId, ct);
        if (already)
            return new CcavenueCallbackResult(
                string.Equals(status, "Success", StringComparison.OrdinalIgnoreCase),
                ourOrderId, status, "duplicate");

        // Match the order (initial payment) or an adjustment payment by our reference.
        var order = await _db.Orders.Include(o => o.StatusHistory)
            .FirstOrDefaultAsync(o => o.PaymentProvider == "ccavenue" && o.Id == ourOrderId, ct);
        var adjustmentPayment = await _db.OrderPayments
            .FirstOrDefaultAsync(p => p.Provider == "ccavenue" && p.ProviderRef == ourOrderId, ct);

        if (order is null && adjustmentPayment is not null)
            order = await LoadFullOrder(adjustmentPayment.OrderId, ct);
        else if (order is not null && adjustmentPayment is not null)
            order = await LoadFullOrder(order.Id, ct);

        var isSuccess = string.Equals(status, "Success", StringComparison.OrdinalIgnoreCase);
        var ccEventType = isSuccess ? "payment.captured" : "payment.failed";

        // eStore orders live in their own table. If no Magenta Press order/adjustment matched this id,
        // try to confirm an eStore order here and return early (its confirmation is self-contained).
        if (order is null && adjustmentPayment is null)
        {
            var estoreOrder = await _db.EstoreOrders.Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.PaymentProvider == "ccavenue" && o.Id == ourOrderId, ct);
            if (estoreOrder is not null)
            {
                var estoreApplied = ApplyEstoreEvent(estoreOrder, isSuccess, trackingId);
                _db.PaymentEvents.Add(new PaymentEvent
                {
                    Provider = "ccavenue", EventId = dedupeId, EventType = ccEventType, OrderId = estoreOrder.Id
                });
                await _db.SaveChangesAsync(ct);
                if (estoreApplied)
                    await _audit.WriteAsync("system", $"estore.payment.ccavenue.{status.ToLowerInvariant()}",
                        $"estore-orders/{estoreOrder.Id}", new { estoreOrder.PaymentStatus, estoreOrder.Status, trackingId }, ct);
                _log.LogInformation("CCAvenue callback (eStore) for order {OrderId}: status={Status}, applied={Applied}", ourOrderId, status, estoreApplied);
                return new CcavenueCallbackResult(isSuccess, ourOrderId, status, estoreApplied ? "applied" : "ignored");
            }
        }

        bool applied = false;
        if (order is not null)
        {
            applied = adjustmentPayment is not null
                ? ApplyAdjustmentEvent(order, adjustmentPayment, ccEventType)
                : ApplyEvent(order, ccEventType);
            if (applied && isSuccess && order.PaymentProvider == "ccavenue" && !string.IsNullOrWhiteSpace(trackingId))
                order.PaymentReference = trackingId;
        }

        _db.PaymentEvents.Add(new PaymentEvent
        {
            Provider = "ccavenue",
            EventId = dedupeId,
            EventType = ccEventType,
            OrderId = order?.Id
        });
        await _db.SaveChangesAsync(ct);

        if (applied && order is not null)
            await _audit.WriteAsync("system", $"payment.ccavenue.{status.ToLowerInvariant()}", $"orders/{order.Id}",
                new { order.PaymentStatus, order.Status, trackingId }, ct);

        _log.LogInformation("CCAvenue callback for order {OrderId}: status={Status}, applied={Applied}", ourOrderId, status, applied);
        return new CcavenueCallbackResult(isSuccess, ourOrderId, status, applied ? "applied" : (order is null ? "no_matching_order" : "ignored"));
    }

        private Task<Order?> LoadFullOrder(string orderId, CancellationToken ct)
        => _db.Orders
            .Include(o => o.StatusHistory)
            .Include(o => o.Adjustments)
            .Include(o => o.Payments)
            .Include(o => o.Refunds)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

    /// <summary>
    /// Apply a webhook event to an adjustment payment: on capture, mark the payment succeeded and
    /// settle any covered adjustments (moving the order toward ready-for-dispatch). Never downgrades
    /// a payment that already succeeded.
    /// </summary>
    private static bool ApplyAdjustmentEvent(Order order, OrderPayment payment, string eventType)
    {
        switch (eventType)
        {
            case "payment.captured":
            case "order.paid":
                if (payment.Status == PaymentRecordStatus.Succeeded) return false;
                payment.Status = PaymentRecordStatus.Succeeded;
                payment.CapturedAt = DateTime.UtcNow;
                AdjustmentService.ApplyAdjustmentSettlement(order, "system");
                return true;

            case "payment.failed":
                if (payment.Status == PaymentRecordStatus.Succeeded) return false;
                if (payment.Status == PaymentRecordStatus.Failed) return false;
                payment.Status = PaymentRecordStatus.Failed;
                return true;

            default:
                return false;
        }
    }

        /// <summary>Applies a Razorpay event type to the order. Returns true if anything changed.</summary>
    // Forward-only confirmation for an eStore order (no adjustment ledger). Returns true if it changed.
    private static bool ApplyEstoreEvent(MagentaPress.Domain.Entities.EstoreOrder order, bool isSuccess, string? trackingId)
    {
        if (isSuccess)
        {
            if (order.PaymentStatus == PaymentStatus.Succeeded) return false;
            order.PaymentStatus = PaymentStatus.Succeeded;
            if (order.Status == OrderStatus.PaymentPending)
            {
                order.StatusHistory.Add(new MagentaPress.Domain.Entities.EstoreOrderStatusHistory
                { From = OrderStatus.PaymentPending, To = OrderStatus.Confirmed, Actor = "system" });
                order.Status = OrderStatus.Confirmed;
            }
            if (!string.IsNullOrWhiteSpace(trackingId)) order.PaymentReference = trackingId;
            order.UpdatedAt = DateTime.UtcNow;
            return true;
        }
        else
        {
            if (order.PaymentStatus == PaymentStatus.Succeeded) return false; // don't override a capture
            if (order.PaymentStatus == PaymentStatus.Failed) return false;
            order.PaymentStatus = PaymentStatus.Failed;
            order.UpdatedAt = DateTime.UtcNow;
            return true;
        }
    }

    private static bool ApplyEvent(Order order, string eventType)
    {
        switch (eventType)
        {
            case "payment.captured":
            case "order.paid":
                if (order.PaymentStatus == PaymentStatus.Succeeded) return false;
                order.PaymentStatus = PaymentStatus.Succeeded;
                if (order.Status == OrderStatus.PaymentPending)
                {
                    order.StatusHistory.Add(new OrderStatusHistory
                    {
                        From = OrderStatus.PaymentPending, To = OrderStatus.Confirmed, Actor = "system"
                    });
                    order.Status = OrderStatus.Confirmed;
                }
                order.UpdatedAt = DateTime.UtcNow;
                return true;

            case "payment.failed":
                if (order.PaymentStatus == PaymentStatus.Succeeded) return false; // don't override a capture
                if (order.PaymentStatus == PaymentStatus.Failed) return false;
                order.PaymentStatus = PaymentStatus.Failed;
                order.UpdatedAt = DateTime.UtcNow;
                return true;

            case "refund.created":
            case "refund.processed":
                if (order.PaymentStatus == PaymentStatus.Refunded) return false;
                order.PaymentStatus = PaymentStatus.Refunded;
                order.UpdatedAt = DateTime.UtcNow;
                return true;

            default:
                return false;
        }
    }

    /// <summary>Digs out <c>payload.payment.entity.order_id</c> (or the refund's order id) from a webhook body.</summary>
    private static string? ExtractRazorpayOrderId(JsonElement root)
    {
        if (!root.TryGetProperty("payload", out var payload)) return null;

        foreach (var key in new[] { "payment", "refund", "order" })
        {
            if (payload.TryGetProperty(key, out var holder)
                && holder.TryGetProperty("entity", out var entity))
            {
                if (key == "order" && entity.TryGetProperty("id", out var oid))
                    return oid.GetString();
                if (entity.TryGetProperty("order_id", out var orderId))
                    return orderId.GetString();
            }
        }
        return null;
    }

    private static bool VerifySignature(string body, string signature, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(body));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();
        // Constant-time comparison.
        var provided = signature.Trim().ToLowerInvariant();
        if (expected.Length != provided.Length) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(provided));
    }

    private static string StableId(string body)
    {
        using var sha = SHA256.Create();
        return "sha_" + Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }
}
