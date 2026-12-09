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
    [JsonPropertyName("payment_pending")] PaymentPending,
    [JsonPropertyName("confirmed")]        Confirmed,
    [JsonPropertyName("processing")]       Processing,
    [JsonPropertyName("shipped")]          Shipped,
    [JsonPropertyName("delivered")]        Delivered,
    [JsonPropertyName("cancelled")]        Cancelled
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
