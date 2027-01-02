using System.ComponentModel.DataAnnotations;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.Admin;

// ---------- Products ----------
public class AdminBookUpsertRequest
{
    [Required, MaxLength(100)] public string Id { get; set; } = string.Empty;
    [Required, RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Slug must be lowercase kebab-case.")]
    public string Slug { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string Title { get; set; } = string.Empty;
    [MaxLength(1500)] public string ShortDescription { get; set; } = string.Empty;
    [MaxLength(20000)] public string Description { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string Author { get; set; } = string.Empty;
    [MaxLength(200)] public string Publisher { get; set; } = string.Empty;
    [MaxLength(20)] public string? Isbn10 { get; set; }
    [MaxLength(20)] public string? Isbn13 { get; set; }
    [MaxLength(100)] public string? Edition { get; set; }
    public int? Pages { get; set; }
    [MaxLength(100)] public string? Binding { get; set; }
    public ProductType Type { get; set; } = ProductType.PhysicalBook;
    [Required] public string Category { get; set; } = string.Empty;
    public List<string> CategoryPath { get; set; } = new();
    [MaxLength(200)] public string Collection { get; set; } = string.Empty;
    [MaxLength(200)] public string Series { get; set; } = string.Empty;
    [MaxLength(100)] public string SeriesCode { get; set; } = string.Empty;
    [Required, MaxLength(80)] public string Language { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    [Range(0, double.MaxValue)] public decimal Price { get; set; }
    [Range(0, int.MaxValue)] public int PriceMinor { get; set; }
    // Optional USD price for international orders. Price is major units (e.g. 5.00);
    // PriceMinorUsd is cents (e.g. 500). Leave null to fall back to the INR price for USD orders.
    [Range(0, double.MaxValue)] public decimal? PriceUsd { get; set; }
    [Range(0, int.MaxValue)] public int? PriceMinorUsd { get; set; }
    public decimal? Mrp { get; set; }
    [MaxLength(100)] public string Sku { get; set; } = string.Empty;
    [MaxLength(100)] public string ProductCode { get; set; } = string.Empty;
    public Availability Availability { get; set; } = Availability.Available;
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }
    [MaxLength(500)] public string ShippingNote { get; set; } = string.Empty;
    public List<string> SourceImages { get; set; } = new();
    [MaxLength(2048)] public string Image { get; set; } = string.Empty;
    [MaxLength(2048)] public string BackImage { get; set; } = string.Empty;
    [MaxLength(2048)] public string SpineImage { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public bool Featured { get; set; }
    [MaxLength(10000)] public string SearchText { get; set; } = string.Empty;
    [MaxLength(2048)] public string SourceUrl { get; set; } = string.Empty;
    [MaxLength(500)] public string? DigitalStoragePath { get; set; }
}

public class InventoryAdjustRequest
{
    [Required] public string BookId { get; set; } = string.Empty;
    public int Delta { get; set; } // positive to add, negative to remove
    [MaxLength(200)] public string Reason { get; set; } = "manual_adjustment";
}

// ---------- Orders ----------
public class AdminOrderPatchRequest
{
    public OrderStatus? Status { get; set; }
    [MaxLength(100)] public string? TrackingCode { get; set; }
    public RequestStatus? CancellationStatus { get; set; }
    public RequestStatus? ReturnStatus { get; set; }
}

// ---------- Categories ----------
public class CategoryUpsertRequest
{
    [Required, MaxLength(100)] public string Id { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string Name { get; set; } = string.Empty;
    [Required, RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$")] public string Slug { get; set; } = string.Empty;
    [MaxLength(1000)] public string Description { get; set; } = string.Empty;
    public int Order { get; set; } = 999;
    public ProductStatus Status { get; set; } = ProductStatus.Published;
}

// ---------- Content ----------
public class ContentPageUpsertRequest
{
    [Required, MaxLength(200)] public string Slug { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    [MaxLength(1500)] public string ShortDescription { get; set; } = string.Empty;
    [MaxLength(2048)] public string SourceUrl { get; set; } = string.Empty;
    public ProductStatus Status { get; set; } = ProductStatus.Published;
}

public class CmsSettingsRequest
{
    public string Announcement { get; set; } = string.Empty;
    public string HeroEyebrow { get; set; } = string.Empty;
    public string HeroTitle { get; set; } = string.Empty;
    public string HeroBody { get; set; } = string.Empty;
    public List<string> FeaturedProductIds { get; set; } = new();
}

public class ShippingSettingsRequest
{
    [Range(0, int.MaxValue)] public int BaseRateMinor { get; set; }
    public int? FreeShippingThresholdMinor { get; set; }
    public List<string> ServiceablePincodes { get; set; } = new();
    [MaxLength(300)] public string DeliveryEstimate { get; set; } = string.Empty;
    public bool PreviewAcceptAnySixDigitPin { get; set; } = true;
}

// ---------- Roles / customers ----------
public class SetRoleRequest
{
    [Required] public string UserId { get; set; } = string.Empty;
    /// <summary>One of the admin role wire values, or null/empty to demote to a plain customer.</summary>
    public string? Role { get; set; }
    /// <summary>Which store this admin manages: "magenta_press" or "estore". Null = unscoped
    /// (only meaningful for a super_admin, who then manages both). Ignored when demoting to customer.</summary>
    public string? Store { get; set; }
}

public class CustomerDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Role { get; set; }
    public int OrderCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminDashboardDto
{
    public int TotalProducts { get; set; }
    public int PublishedProducts { get; set; }
    public int TotalOrders { get; set; }
    public int PendingOrders { get; set; }
    public int TotalCustomers { get; set; }
    public long RevenueMinor { get; set; }
    public int OpenEnquiries { get; set; }
}
