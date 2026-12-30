using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>
/// A product sold on the eStore. Fully separate from <see cref="Book"/> (its own table), so eStore
/// and Magenta Press catalogues never mix. Shares the same pricing conventions (minor units are
/// authoritative; optional USD price) and status/inventory model.
/// </summary>
public class EstoreProduct
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string Brand { get; set; } = string.Empty;        // general-product equivalent of "publisher"

    // Category + grouping (free-text ids, like the book catalogue).
    public string CategoryId { get; set; } = string.Empty;
    public List<string> CategoryPath { get; set; } = new();
    public string Collection { get; set; } = string.Empty;

    // Pricing — minor units are authoritative.
    public string Currency { get; set; } = "INR";
    public decimal Price { get; set; }
    public int PriceMinor { get; set; }
    public decimal? Mrp { get; set; }
    public decimal? PriceUsd { get; set; }
    public int? PriceMinorUsd { get; set; }

    public string Sku { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;

    // Inventory.
    public Availability Availability { get; set; } = Availability.Available;
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }

    public string ShippingNote { get; set; } = string.Empty;

    // Images.
    public string Image { get; set; } = string.Empty;
    public string BackImage { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();

    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public bool Featured { get; set; }
    public string SearchText { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}

/// <summary>An item in a customer's eStore cart (separate from the Magenta Press cart).</summary>
public class EstoreCartItem
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public string ProductId { get; set; } = string.Empty;
    public EstoreProduct? Product { get; set; }

    public int Quantity { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>An eStore order. Separate from the Magenta Press Order; shares the generic address/status enums.</summary>
public class EstoreOrder
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string Email { get; set; } = string.Empty;

    public List<EstoreOrderItem> Items { get; set; } = new();

    public int SubtotalMinor { get; set; }
    public int ShippingMinor { get; set; }
    public int TotalMinor { get; set; }
    public string Currency { get; set; } = "INR";

    public OrderStatus Status { get; set; } = OrderStatus.PaymentPending;
    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
    public string PaymentProvider { get; set; } = "disabled";
    public string? PaymentReference { get; set; }

    public OrderAddress Address { get; set; } = new();
    public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }
    public bool InventoryReserved { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<EstoreOrderStatusHistory> StatusHistory { get; set; } = new();
}

public class EstoreOrderItem
{
    public long Id { get; set; }
    public string OrderId { get; set; } = string.Empty;
    public EstoreOrder? Order { get; set; }

    public string ProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;

    public int Quantity { get; set; }
    public int PriceMinor { get; set; }
    public string Currency { get; set; } = "INR";
}

public class EstoreOrderStatusHistory
{
    public long Id { get; set; }
    public string OrderId { get; set; } = string.Empty;
    public EstoreOrder? Order { get; set; }
    public OrderStatus From { get; set; }
    public OrderStatus To { get; set; }
    public string Actor { get; set; } = string.Empty;
    public DateTime At { get; set; } = DateTime.UtcNow;
}
