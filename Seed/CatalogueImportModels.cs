using System.Text.Json.Serialization;

namespace MagentaPress.Seed;

// Shapes matching the storefront's research/data JSON, used only during import.
public class ImportProduct
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("shortDescription")] public string ShortDescription { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("author")] public string Author { get; set; } = "";
    [JsonPropertyName("publisher")] public string Publisher { get; set; } = "";
    [JsonPropertyName("isbn10")] public string? Isbn10 { get; set; }
    [JsonPropertyName("isbn13")] public string? Isbn13 { get; set; }
    [JsonPropertyName("edition")] public string? Edition { get; set; }
    [JsonPropertyName("pages")] public int? Pages { get; set; }
    [JsonPropertyName("binding")] public string? Binding { get; set; }
    [JsonPropertyName("type")] public string Type { get; set; } = "physical_book";
    [JsonPropertyName("category")] public string Category { get; set; } = "books";
    [JsonPropertyName("categoryPath")] public List<string> CategoryPath { get; set; } = new();
    [JsonPropertyName("collection")] public string Collection { get; set; } = "";
    [JsonPropertyName("series")] public string Series { get; set; } = "";
    [JsonPropertyName("seriesCode")] public string SeriesCode { get; set; } = "";
    [JsonPropertyName("language")] public string Language { get; set; } = "";
    [JsonPropertyName("currency")] public string Currency { get; set; } = "INR";
    [JsonPropertyName("price")] public decimal Price { get; set; }
    [JsonPropertyName("priceMinor")] public int PriceMinor { get; set; }
    [JsonPropertyName("priceUsd")] public decimal? PriceUsd { get; set; }
    [JsonPropertyName("priceMinorUsd")] public int? PriceMinorUsd { get; set; }
    [JsonPropertyName("mrp")] public decimal? Mrp { get; set; }
    [JsonPropertyName("sku")] public string Sku { get; set; } = "";
    [JsonPropertyName("productCode")] public string ProductCode { get; set; } = "";
    [JsonPropertyName("availability")] public string Availability { get; set; } = "available";
    [JsonPropertyName("stock")] public int? Stock { get; set; }
    [JsonPropertyName("trackInventory")] public bool TrackInventory { get; set; }
    [JsonPropertyName("shippingNote")] public string ShippingNote { get; set; } = "";
    [JsonPropertyName("sourceImages")] public List<string> SourceImages { get; set; } = new();
    [JsonPropertyName("image")] public string Image { get; set; } = "";
    [JsonPropertyName("backImage")] public string BackImage { get; set; } = "";
    [JsonPropertyName("images")] public List<string> Images { get; set; } = new();
    [JsonPropertyName("editions")] public List<ImportEdition> Editions { get; set; } = new();
    [JsonPropertyName("status")] public string Status { get; set; } = "published";
    [JsonPropertyName("featured")] public bool Featured { get; set; }
    [JsonPropertyName("searchText")] public string SearchText { get; set; } = "";
    [JsonPropertyName("sourceUrl")] public string SourceUrl { get; set; } = "";
}

public class ImportEdition
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("language")] public string Language { get; set; } = "";
}

public class ImportCategory
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("productCount")] public int ProductCount { get; set; }
    [JsonPropertyName("order")] public int? Order { get; set; }
    [JsonPropertyName("sourceStatus")] public string? SourceStatus { get; set; }
    [JsonPropertyName("sourceUrl")] public string? SourceUrl { get; set; }
}
