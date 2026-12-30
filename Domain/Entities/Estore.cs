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
