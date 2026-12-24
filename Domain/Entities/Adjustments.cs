using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>
/// A shipping (or other) adjustment raised by an admin against an order after the customer has
/// already paid the initial total. International shipping is estimated at checkout; once the real
/// courier cost is known the admin creates an adjustment. A positive <see cref="AmountMinor"/>
/// means the customer owes more (actual &gt; estimated); a negative amount means they are owed a
/// refund (actual &lt; estimated). Amounts are in the order's own currency and minor units.
/// An order can have multiple adjustments; each is an immutable financial record.
/// </summary>
public class OrderAdjustment
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    /// <summary>Order currency, snapshotted so the record stands alone (e.g. "USD").</summary>
    public string Currency { get; set; } = "INR";

    /// <summary>The shipping charge the customer was originally quoted/charged (minor units).</summary>
    public int OriginalShippingMinor { get; set; }

    /// <summary>The actual shipping charge confirmed with the courier (minor units).</summary>
    public int ActualShippingMinor { get; set; }

    /// <summary>
    /// The adjustment amount in minor units = Actual - Original. Positive => customer owes more
    /// (collect); negative => customer is owed a refund. Frozen at creation time.
    /// </summary>
    public int AmountMinor { get; set; }

    /// <summary>Customer-facing reason for the adjustment.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Internal-only admin remarks (never shown to the customer).</summary>
    public string? AdminRemarks { get; set; }

    public AdjustmentStatus Status { get; set; } = AdjustmentStatus.Pending;

    /// <summary>
    /// Opaque, single-use-ish token embedded in the secure payment link emailed to the customer
    /// so they can settle this adjustment without being logged in. Cleared once paid.
    /// </summary>
    public string? PaymentToken { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SettledAt { get; set; }
}

/// <summary>
/// An append-only payment record against an order. The initial checkout payment and every
/// adjustment payment are stored here as separate rows so the original payment is never
/// overwritten and the full payment history is auditable. For Razorpay, <see cref="ProviderRef"/>
/// holds the Razorpay order id so the webhook can match the captured payment back to this row.
/// </summary>
public class OrderPayment
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    /// <summary>Which adjustment this payment settles, if it is an adjustment payment.</summary>
    public string? AdjustmentId { get; set; }
    public OrderAdjustment? Adjustment { get; set; }

    public PaymentKind Kind { get; set; } = PaymentKind.Initial;

    /// <summary>Amount of this payment in minor units, in <see cref="Currency"/>.</summary>
    public int AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";

    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Pending;

    public string Provider { get; set; } = "disabled"; // "razorpay" | "test" | "disabled"
    /// <summary>Provider reference (Razorpay order id for the webhook to match against).</summary>
    public string? ProviderRef { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CapturedAt { get; set; }
}

/// <summary>
/// A refund issued against an order, typically when actual shipping turned out lower than the
/// estimate the customer already paid. Kept separate from payments so money-in and money-out are
/// never conflated. Amounts are positive minor units in the order currency.
/// </summary>
public class OrderRefund
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    /// <summary>The adjustment that triggered this refund, if any.</summary>
    public string? AdjustmentId { get; set; }

    /// <summary>Refund amount in minor units (positive), in <see cref="Currency"/>.</summary>
    public int AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";

    public string Reason { get; set; } = string.Empty;

    public string Provider { get; set; } = "manual"; // "razorpay" | "manual"
    public string? ProviderRef { get; set; }

    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
