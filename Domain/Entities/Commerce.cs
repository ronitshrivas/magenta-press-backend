using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>A shipping address belonging to a user.</summary>
public class Address
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
    public bool IsDefault { get; set; }
}

/// <summary>A line in a user's server-side cart. Price is NOT stored here; it is always
/// resolved from the catalogue at read/checkout time so the client cannot tamper with it.</summary>
public class CartItem
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public string BookId { get; set; } = string.Empty;
    public Book? Book { get; set; }

    public int Quantity { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A saved (wishlist) product for a user.</summary>
public class WishlistItem
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public string BookId { get; set; } = string.Empty;
    public Book? Book { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// A placed order. Totals are computed server-side at checkout and frozen here. The
/// shipping address is snapshotted into the owned <see cref="OrderAddress"/> so later
/// edits to the user's address book never change historical orders.
/// </summary>
public class Order
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string Email { get; set; } = string.Empty;

    public List<OrderItem> Items { get; set; } = new();

    public int SubtotalMinor { get; set; }
    public int ShippingMinor { get; set; }
    public int TotalMinor { get; set; }

    /// <summary>
    /// The order total at the moment of checkout, before any adjustment. Frozen here so the
    /// "original order total" on the admin summary is never changed by later adjustments. When an
    /// order predates the adjustment feature this equals <see cref="TotalMinor"/>.
    /// </summary>
    public int OriginalTotalMinor { get; set; }

    public string Currency { get; set; } = "INR";

    public OrderStatus Status { get; set; } = OrderStatus.PaymentPending;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public string PaymentProvider { get; set; } = "disabled"; // "emulator" | "razorpay" | "disabled" | "test"
    public string? PaymentReference { get; set; }

    // Snapshotted shipping address.
    public OrderAddress Address { get; set; } = new();

    public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }

    // True while stock has been decremented for this order (so a cancellation can restore it).
    public bool InventoryReserved { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<OrderStatusHistory> StatusHistory { get; set; } = new();

    // Post-checkout financial records. Adjustments raise/lower what is owed; payments are an
    // append-only ledger (initial + each adjustment payment); refunds return money out.
    public List<OrderAdjustment> Adjustments { get; set; } = new();
    public List<OrderPayment> Payments { get; set; } = new();
    public List<OrderRefund> Refunds { get; set; } = new();
}

/// <summary>A snapshot of the purchased product at the moment of ordering.</summary>
public class OrderItem
{
    public long Id { get; set; }
    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    public string BookId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public ProductType Type { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;

    public int Quantity { get; set; }
    public int PriceMinor { get; set; } // unit price snapshot, in minor units
    public string Currency { get; set; } = "INR";
}

/// <summary>Owned value object: the shipping address frozen onto an order.</summary>
public class OrderAddress
{
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Pincode { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
}

/// <summary>An append-only record of an order's status change.</summary>
public class OrderStatusHistory
{
    public long Id { get; set; }
    public string OrderId { get; set; } = string.Empty;
    public Order? Order { get; set; }

    public OrderStatus From { get; set; }
    public OrderStatus To { get; set; }
    public string Actor { get; set; } = string.Empty;
    public DateTime At { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// A short-lived, single-use download ticket for a protected digital product the user has
/// purchased. Mirrors the storefront's 60-second signed-ticket flow.
/// </summary>
public class DownloadTicket
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string UserId { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public string BookId { get; set; } = string.Empty;
    public string StoragePath { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsUsable => UsedAt is null && DateTime.UtcNow < ExpiresAt;
}

/// <summary>An inventory adjustment record (reservation on checkout, restoration on cancel).</summary>
public class InventoryLog
{
    public long Id { get; set; }
    public string BookId { get; set; } = string.Empty;
    public int Delta { get; set; }
    public string Reason { get; set; } = string.Empty; // e.g. "checkout_reserve", "admin_cancellation"
    public string? OrderId { get; set; }
    public string Actor { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
