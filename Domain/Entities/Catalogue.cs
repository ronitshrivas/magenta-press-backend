using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>
/// A product in the catalogue. In MagentaPress this is predominantly a book, but the
/// <see cref="Type"/> covers ebooks, audiobooks, DVDs, CDs, USBs and digital downloads.
/// Prices are stored in minor units (paise) as the authoritative value; <see cref="Price"/>
/// is the major-unit convenience mirror. The server is the single source of truth for price.
/// </summary>
public class Book
{
    // Business id (matches the storefront's string product id, e.g. "8304").
    public string Id { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;
    public string Publisher { get; set; } = string.Empty;

    public string? Isbn10 { get; set; }
    public string? Isbn13 { get; set; }
    public string? Edition { get; set; }
    public int? Pages { get; set; }
    public string? Binding { get; set; }

    public ProductType Type { get; set; } = ProductType.PhysicalBook;

    // Category relationship (by slug/id, e.g. "books").
    public string CategoryId { get; set; } = string.Empty;
    public Category? Category { get; set; }

    // Breadcrumb path, persisted as JSON (e.g. ["Shop","Books","Latest Books"]).
    public List<string> CategoryPath { get; set; } = new();

    public string Collection { get; set; } = string.Empty;
    public string Series { get; set; } = string.Empty;
    public string SeriesCode { get; set; } = string.Empty;

    // Language relationship (by name, e.g. "Punjabi").
    public string Language { get; set; } = string.Empty;

    public string Currency { get; set; } = "INR";
    public decimal Price { get; set; }       // major units (e.g. 390)
    public int PriceMinor { get; set; }       // minor units / paise (e.g. 39000) -- authoritative
    public decimal? Mrp { get; set; }

    // Optional USD price for international display. Null => the book has no USD price set
    // and USD requests fall back to the INR price. PriceMinorUsd is in cents (e.g. 500 = $5.00).
    public decimal? PriceUsd { get; set; }     // major units (e.g. 5.00)
    public int? PriceMinorUsd { get; set; }    // minor units / cents (e.g. 500)

    public string Sku { get; set; } = string.Empty;
    public string ProductCode { get; set; } = string.Empty;

    public Availability Availability { get; set; } = Availability.Available;
    public int? Stock { get; set; }
    public bool TrackInventory { get; set; }

    public string ShippingNote { get; set; } = string.Empty;

    // Image asset paths, persisted as JSON.
    public List<string> SourceImages { get; set; } = new();
    public string Image { get; set; } = string.Empty;        // front / primary cover
    public string BackImage { get; set; } = string.Empty;    // back cover / back face
    public string SpineImage { get; set; } = string.Empty;   // spine (narrow shelf-facing side)
    public List<string> Images { get; set; } = new();

    public List<Edition> Editions { get; set; } = new();

    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public bool Featured { get; set; }
    public string SearchText { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;

    // Protected-download storage path for digital products. Must live under
    // "private-purchases/" and never contain path traversal. Null for physical goods.
    public string? DigitalStoragePath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}

/// <summary>A language edition of a work, surfaced on product detail pages.</summary>
public class Edition
{
    public long Id { get; set; }
    public string EditionKey { get; set; } = string.Empty; // the storefront edition "id"
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Language { get; set; } = string.Empty;

    public string BookId { get; set; } = string.Empty;
    public Book? Book { get; set; }
}

/// <summary>A storefront category (e.g. Books, Audio CDs, DVDs).</summary>
public class Category
{
    public string Id { get; set; } = string.Empty; // slug-like id, e.g. "books"
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Published;
    public int Order { get; set; } = 999;
    public string? SourceStatus { get; set; }
    public string? SourceUrl { get; set; }

    public List<Book> Books { get; set; } = new();
}

/// <summary>A catalogue language (used for filtering).</summary>
public class Language
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty; // e.g. "Punjabi"
    public string Code { get; set; } = string.Empty; // optional ISO code
    public int ProductCount { get; set; }
}

/// <summary>A managed book series (e.g. "Harry Potter"), so books can be grouped without free-text typos.</summary>
public class Series
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty; // e.g. "Harry Potter"
    public string Code { get; set; } = string.Empty; // optional short code, e.g. "HP"
    public int ProductCount { get; set; }
}
