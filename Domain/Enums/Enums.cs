using System.Text.Json.Serialization;

namespace MagentaPress.Domain.Enums;

// All enums are serialized as the lower_snake / kebab string values used by the
// MagentaPress storefront, so the .NET API stays wire-compatible with the existing
// Next.js client and data model.

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProductType
{
    [JsonPropertyName("physical_book")] PhysicalBook,
    [JsonPropertyName("ebook")]         Ebook,
    [JsonPropertyName("audiobook")]     Audiobook,
    [JsonPropertyName("dvd")]           Dvd,
    [JsonPropertyName("cd")]            Cd,
    [JsonPropertyName("usb")]           Usb,
    [JsonPropertyName("digital")]       Digital
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Availability
{
    [JsonPropertyName("available")]   Available,
    [JsonPropertyName("unavailable")] Unavailable,
    [JsonPropertyName("preorder")]    Preorder
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ProductStatus
{
    [JsonPropertyName("published")] Published,
    [JsonPropertyName("draft")]     Draft,
    [JsonPropertyName("deleted")]   Deleted
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OrderStatus
{
    [JsonPropertyName("payment_pending")]              PaymentPending,
    [JsonPropertyName("confirmed")]                    Confirmed,
    [JsonPropertyName("processing")]                   Processing,
    // Set when a shipping adjustment with an unpaid outstanding balance exists. Dispatch is
    // blocked in this state until the customer settles the outstanding amount.
    [JsonPropertyName("awaiting_adjustment_payment")]  AwaitingAdjustmentPayment,
    // All payments settled and the order is cleared to be packed and dispatched.
    [JsonPropertyName("ready_for_dispatch")]           ReadyForDispatch,
    [JsonPropertyName("shipped")]                      Shipped,
    [JsonPropertyName("delivered")]                    Delivered,
    [JsonPropertyName("cancelled")]                    Cancelled
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentStatus
{
    [JsonPropertyName("pending")]   Pending,
    [JsonPropertyName("succeeded")] Succeeded,
    [JsonPropertyName("failed")]    Failed,
    [JsonPropertyName("refunded")]  Refunded
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RequestStatus
{
    [JsonPropertyName("requested")] Requested,
    [JsonPropertyName("approved")]  Approved,
    [JsonPropertyName("rejected")]  Rejected
}

// Admin roles map to the privilege matrix defined in Infrastructure/Auth/AdminPrivileges.cs.
[JsonConverter(typeof(JsonStringEnumConverter))]
/// <summary>Which storefront an admin or product belongs to. Shared authentication; separate catalogues.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Store
{
    [JsonPropertyName("magenta_press")] MagentaPress,
    [JsonPropertyName("estore")]        Estore
}

public enum AdminRole
{
    [JsonPropertyName("super_admin")]      SuperAdmin,
    [JsonPropertyName("admin")]            Admin,
    [JsonPropertyName("product_manager")]  ProductManager,
    [JsonPropertyName("order_manager")]    OrderManager,
    [JsonPropertyName("content_manager")]  ContentManager
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EnquiryStatus
{
    [JsonPropertyName("new")]      New,
    [JsonPropertyName("resolved")] Resolved
}


// Classifies a payment record against an order: the initial checkout payment, or a later
// payment that settles a shipping adjustment's outstanding balance.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentKind
{
    [JsonPropertyName("initial")]    Initial,
    [JsonPropertyName("adjustment")] Adjustment
}

// Lifecycle of a single payment record (initial or adjustment). Mirrors PaymentStatus but is
// scoped to one payment attempt rather than the order as a whole.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PaymentRecordStatus
{
    [JsonPropertyName("pending")]   Pending,
    [JsonPropertyName("succeeded")] Succeeded,
    [JsonPropertyName("failed")]    Failed
}

// Lifecycle of a shipping adjustment: created and awaiting customer payment, settled once the
// outstanding amount is paid, cancelled if voided, or refunded when actual shipping was lower
// and money is returned to the customer.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AdjustmentStatus
{
    [JsonPropertyName("pending")]   Pending,
    [JsonPropertyName("paid")]      Paid,
    [JsonPropertyName("cancelled")] Cancelled,
    [JsonPropertyName("refunded")]  Refunded
}
