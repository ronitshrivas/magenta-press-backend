using System.ComponentModel.DataAnnotations;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.Commerce;

// ---------- Admin: create a shipping adjustment ----------

/// <summary>
/// Admin request to raise a shipping adjustment on an order. The caller supplies the original and
/// actual shipping charges (minor units, order currency); the outstanding/refund amount is
/// computed server-side as Actual - Original and is never taken from the client.
/// </summary>
public class CreateAdjustmentRequest
{
    [Range(0, int.MaxValue)] public int OriginalShippingMinor { get; set; }
    [Range(0, int.MaxValue)] public int ActualShippingMinor { get; set; }

    [Required, MaxLength(500)] public string Reason { get; set; } = string.Empty;
    [MaxLength(2000)] public string? AdminRemarks { get; set; }

    /// <summary>When true and an amount is owed, immediately email the secure payment link.</summary>
    public bool SendPaymentRequest { get; set; } = true;
}

public class AdjustmentDto
{
    public string Id { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    public int OriginalShippingMinor { get; set; }
    public int ActualShippingMinor { get; set; }
    public int AmountMinor { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? AdminRemarks { get; set; }
    public AdjustmentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SettledAt { get; set; }
}

public class PaymentRecordDto
{
    public string Id { get; set; } = string.Empty;
    public string? AdjustmentId { get; set; }
    public PaymentKind Kind { get; set; }
    public int AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public PaymentRecordStatus Status { get; set; }
    public string Provider { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? CapturedAt { get; set; }
}

public class RefundDto
{
    public string Id { get; set; } = string.Empty;
    public string? AdjustmentId { get; set; }
    public int AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Full financial summary of an order for the admin order-details view (spec §9). All amounts are
/// in the order currency, minor units. OutstandingMinor &gt; 0 blocks dispatch.
/// </summary>
public class OrderSummaryDto
{
    public string OrderId { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";

    public int OriginalTotalMinor { get; set; }
    public int TotalAdjustmentsMinor { get; set; }
    public int RevisedTotalMinor { get; set; }
    public int TotalPaymentsReceivedMinor { get; set; }
    public int TotalRefundsMinor { get; set; }
    public int OutstandingMinor { get; set; }

    public OrderStatus FulfilmentStatus { get; set; }
    public bool CanDispatch { get; set; }

    public List<AdjustmentDto> Adjustments { get; set; } = new();
    public List<PaymentRecordDto> Payments { get; set; } = new();
    public List<RefundDto> Refunds { get; set; } = new();
}

// ---------- Customer: pay an outstanding balance ----------

/// <summary>
/// Begin paying an order's outstanding balance. Either an authenticated customer calls this for
/// their own order, or an unauthenticated caller provides the secure <see cref="Token"/> from the
/// emailed payment link. No new order is created — the payment is linked to the existing order.
/// </summary>
public class PayOutstandingRequest
{
    /// <summary>Secure token from the emailed payment link (for unauthenticated settlement).</summary>
    public string? Token { get; set; }
}

/// <summary>
/// The result of starting an outstanding-balance payment: how much is being collected and the
/// provider handle the browser needs to open checkout (e.g. the Razorpay order id).
/// </summary>
public class OutstandingPaymentDto
{
    public string OrderId { get; set; } = string.Empty;
    public string PaymentId { get; set; } = string.Empty;
    public int AmountMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public string Provider { get; set; } = string.Empty;
    public string? ProviderRef { get; set; }
    /// <summary>True when the payment already succeeded synchronously (test provider).</summary>
    public bool Settled { get; set; }
}
