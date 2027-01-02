using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.Catalogue;

/// <summary>Lightweight list/grid representation of a product (mirrors ProductSummary).</summary>
public class BookSummaryDto
{
    public string Id { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string BackImage { get; set; } = string.Empty;
    public string SpineImage { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int PriceMinor { get; set; }
    // Optional USD price (null when not set; USD orders then fall back to the INR price).
    public decimal? PriceUsd { get; set; }
    public int? PriceMinorUsd { get; set; }
    public string Currency { get; set; } = "INR";
    public string CurrencySymbol { get; set; } = "₹"; // ₹ for INR, $ for USD
    public Availability Availability { get; set; }
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Series { get; set; } = string.Empty;
    public bool Featured { get; set; }
    public ProductType Type { get; set; }
}

public class EditionDto
{
    public string Id { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;
}

/// <summary>Full product-detail representation (mirrors Product).</summary>
public class BookDetailDto : BookSummaryDto
{
    public string Description { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;
    public string? Isbn10 { get; set; }
    public string? Isbn13 { get; set; }
    public string? Edition { get; set; }
    public int? Pages { get; set; }
    public string? Binding { get; set; }
    public List<string> CategoryPath { get; set; } = new();
    public string Collection { get; set; } = string.Empty;
    public string SeriesCode { get; set; } = string.Empty;
    public decimal? Mrp { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;
    public string ShippingNote { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
    public List<EditionDto> Editions { get; set; } = new();
}

public class CategoryDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int Order { get; set; }
}

public class LanguageDto
{
    public string Name { get; set; } = string.Empty;
    public int ProductCount { get; set; }
}

/// <summary>A book series for the storefront/admin dropdown.</summary>
public class SeriesDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int ProductCount { get; set; }
}

/// <summary>Admin request to create a series or a language (name required, code optional).</summary>
public class CatalogueTermCreateRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
}

/// <summary>Query parameters for the catalogue list endpoint.</summary>
public class CatalogueQuery
{
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? Language { get; set; }
    public string? Availability { get; set; }
    public int? MaxPriceMinor { get; set; }
    public string? Sort { get; set; } // popular | newest | price-asc | price-desc
    public string? Currency { get; set; } // "INR" (default) | "USD"
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 24;
}
