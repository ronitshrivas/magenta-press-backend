using System.ComponentModel.DataAnnotations;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.Estore;

/// <summary>eStore product as shown in listings.</summary>
public class EstoreProductSummaryDto
{
    public string Id { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string BackImage { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int PriceMinor { get; set; }
    public decimal? PriceUsd { get; set; }
    public int? PriceMinorUsd { get; set; }
    public string Currency { get; set; } = "INR";
    public string CurrencySymbol { get; set; } = "₹";
    public Availability Availability { get; set; }
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }
    public string Category { get; set; } = string.Empty;
    public bool Featured { get; set; }
}

/// <summary>eStore product detail (adds long description, images, codes).</summary>
public class EstoreProductDetailDto : EstoreProductSummaryDto
{
    public string Description { get; set; } = string.Empty;
    public List<string> CategoryPath { get; set; } = new();
    public string Collection { get; set; } = string.Empty;
    public decimal? Mrp { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public string ShippingNote { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
}

/// <summary>Query parameters for the eStore catalogue list endpoint.</summary>
public class EstoreCatalogueQuery
{
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? Availability { get; set; }
    public int? MaxPriceMinor { get; set; }
    public string? Sort { get; set; }      // popular | newest | price-asc | price-desc
    public string? Currency { get; set; }  // "INR" (default) | "USD"
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
}

/// <summary>Admin create/update request for an eStore product.</summary>
public class EstoreProductUpsertRequest
{
    [MaxLength(100)] public string? Id { get; set; } // null/empty => create new (id generated)
    [Required, RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Slug must be lowercase kebab-case.")]
    public string Slug { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string Name { get; set; } = string.Empty;
    [MaxLength(1500)] public string ShortDescription { get; set; } = string.Empty;
    [MaxLength(20000)] public string Description { get; set; } = string.Empty;
    [MaxLength(200)] public string Brand { get; set; } = string.Empty;
    [Required] public string Category { get; set; } = string.Empty;
    public List<string> CategoryPath { get; set; } = new();
    [MaxLength(200)] public string Collection { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    [Range(0, double.MaxValue)] public decimal Price { get; set; }
    [Range(0, int.MaxValue)] public int PriceMinor { get; set; }
    [Range(0, double.MaxValue)] public decimal? PriceUsd { get; set; }
    [Range(0, int.MaxValue)] public int? PriceMinorUsd { get; set; }
    public decimal? Mrp { get; set; }
    [MaxLength(100)] public string Sku { get; set; } = string.Empty;
    [MaxLength(100)] public string ProductCode { get; set; } = string.Empty;
    public Availability Availability { get; set; } = Availability.Available;
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }
    [MaxLength(500)] public string ShippingNote { get; set; } = string.Empty;
    [MaxLength(2048)] public string Image { get; set; } = string.Empty;
    [MaxLength(2048)] public string BackImage { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public bool Featured { get; set; }
}

/// <summary>Admin inventory adjustment for an eStore product.</summary>
public class EstoreInventoryRequest
{
    [Required] public string ProductId { get; set; } = string.Empty;
    public int Delta { get; set; }          // +/- change; or use SetTo for an absolute value
    public int? SetTo { get; set; }
}

// ---- eStore commerce (cart / checkout / orders) ----

public class EstoreAddToCartRequest
{
    [Required] public string ProductId { get; set; } = string.Empty;
    [Range(1, 20)] public int Quantity { get; set; } = 1;
}

public class EstoreUpdateCartItemRequest
{
    [Range(1, 20)] public int Quantity { get; set; } = 1;
}

public class EstoreCartLineDto
{
    public string ProductId { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public int PriceMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public Availability Availability { get; set; }
    public int LineTotalMinor => PriceMinor * Quantity;
}

public class EstoreCartDto
{
    public List<EstoreCartLineDto> Lines { get; set; } = new();
    public int SubtotalMinor { get; set; }
    public int ItemCount { get; set; }
    public string Currency { get; set; } = "INR";
}

public class EstoreCheckoutRequest
{
    public string? AddressId { get; set; }
    public MagentaPress.Dtos.Commerce.AddressRequest? Address { get; set; }
}

public class EstoreOrderItemDto
{
    public string ProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int PriceMinor { get; set; }
}

public class EstoreOrderDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<EstoreOrderItemDto> Items { get; set; } = new();
    public int SubtotalMinor { get; set; }
    public int ShippingMinor { get; set; }
    public int TotalMinor { get; set; }
    public string Currency { get; set; } = "INR";
    public OrderStatus Status { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public string PaymentProvider { get; set; } = string.Empty;
    public string? PaymentReference { get; set; }
    public MagentaPress.Dtos.Commerce.AddressDto Address { get; set; } = new();
    public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Admin update for an eStore order (status transition, tracking, cancel/return handling).</summary>
public class EstoreAdminOrderPatchRequest
{
    public OrderStatus? Status { get; set; }
    [MaxLength(100)] public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }
}
