namespace MagentaPress.Domain.Entities;

/// <summary>
/// Idempotency ledger for inbound payment-gateway webhook events. Each provider event is
/// recorded exactly once (keyed by the provider's own event id) so that duplicate webhook
/// deliveries — which gateways like Razorpay retry aggressively — are processed only once.
/// </summary>
public class PaymentEvent
{
    /// <summary>Surrogate key.</summary>
    public long Id { get; set; }

    /// <summary>Payment provider name, e.g. "razorpay".</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>The provider's unique event id (e.g. Razorpay "evt_..."), used for de-duplication.</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>The provider event type, e.g. "payment.captured".</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>The order this event was applied to, if it matched one.</summary>
    public string? OrderId { get; set; }

    /// <summary>When the event was received and recorded.</summary>
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}
