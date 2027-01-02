using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Dtos.Common;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface ICatalogueService
{
    Task<PagedResult<BookSummaryDto>> ListAsync(CatalogueQuery query, CancellationToken ct = default);
    Task<BookDetailDto> GetBySlugAsync(string slug, string? currency, CancellationToken ct = default);
    Task<IReadOnlyList<BookSummaryDto>> FeaturedAsync(int limit, string? currency, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> CategoriesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LanguageDto>> LanguagesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SeriesDto>> SeriesAsync(CancellationToken ct = default);
}

/// <summary>
/// Read-side catalogue logic for the public storefront. Only published products are visible.
/// Search/filter/sort semantics match the storefront's commerce.ts.
/// </summary>
public class CatalogueService : ICatalogueService
{
    private readonly AppDbContext _db;
    public CatalogueService(AppDbContext db) => _db = db;

    // Base query: published products only.
    private IQueryable<Book> Published() => _db.Books.AsNoTracking().Where(b => b.Status == ProductStatus.Published);

    public async Task<PagedResult<BookSummaryDto>> ListAsync(CatalogueQuery query, CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = Published();

        if (!string.IsNullOrWhiteSpace(query.Category))
            q = q.Where(b => b.CategoryId == query.Category);

        if (!string.IsNullOrWhiteSpace(query.Language))
            q = q.Where(b => b.Language == query.Language);

        if (!string.IsNullOrWhiteSpace(query.Availability) &&
            Enum.TryParse<Availability>(ToPascal(query.Availability), true, out var avail))
            q = q.Where(b => b.Availability == avail);

        if (query.MaxPriceMinor is int maxPrice)
            q = q.Where(b => b.PriceMinor <= maxPrice);

        // Full-text-ish search: every term must appear in the concatenated searchable fields.
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            foreach (var term in query.Q.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var t = term;
                q = q.Where(b =>
                    b.Title.ToLower().Contains(t) ||
                    b.Author.ToLower().Contains(t) ||
                    b.Language.ToLower().Contains(t) ||
                    b.Series.ToLower().Contains(t) ||
                    b.Id.ToLower().Contains(t) ||
                    b.SearchText.ToLower().Contains(t));
            }
        }

        // Sort.
        q = query.Sort switch
        {
            "price-asc"  => q.OrderBy(b => b.PriceMinor),
            "price-desc" => q.OrderByDescending(b => b.PriceMinor),
            "newest"     => q.OrderByDescending(b => b.CreatedAt),
            _             => q.OrderByDescending(b => b.Featured).ThenByDescending(b => b.CreatedAt) // "popular" / default
        };

        var total = await q.CountAsync(ct);
        var cur = NormalizeCurrency(query.Currency);
        // Project raw entities, then map in memory so currency selection logic stays simple.
        var raw = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = raw.Select(b => ToSummary(b, cur)).ToList();

        return new PagedResult<BookSummaryDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalItems = total
        };
    }

    public async Task<BookDetailDto> GetBySlugAsync(string slug, string? currency, CancellationToken ct = default)
    {
        var book = await Published().Include(b => b.Editions)
            .FirstOrDefaultAsync(b => b.Slug == slug, ct)
            ?? throw AppException.NotFound("Product not found.");
        return ToDetail(book, NormalizeCurrency(currency));
    }

    public async Task<IReadOnlyList<BookSummaryDto>> FeaturedAsync(int limit, string? currency, CancellationToken ct = default)
    {
        var raw = await Published().Where(b => b.Featured)
            .OrderByDescending(b => b.CreatedAt).Take(Math.Clamp(limit, 1, 50)).ToListAsync(ct);
        var cur = NormalizeCurrency(currency);
        return raw.Select(b => ToSummary(b, cur)).ToList();
    }

    public async Task<IReadOnlyList<CategoryDto>> CategoriesAsync(CancellationToken ct = default)
        => await _db.Categories.AsNoTracking()
            .Where(c => c.Status == ProductStatus.Published)
            .OrderBy(c => c.Order).ThenBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id, Name = c.Name, Slug = c.Slug, Description = c.Description,
                ProductCount = c.ProductCount, Order = c.Order
            }).ToListAsync(ct);

    public async Task<IReadOnlyList<LanguageDto>> LanguagesAsync(CancellationToken ct = default)
        => await _db.Languages.AsNoTracking().OrderBy(l => l.Name)
            .Select(l => new LanguageDto { Name = l.Name, ProductCount = l.ProductCount })
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SeriesDto>> SeriesAsync(CancellationToken ct = default)
        => await _db.SeriesList.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new SeriesDto { Id = x.Id, Name = x.Name, Code = x.Code, ProductCount = x.ProductCount })
            .ToListAsync(ct);

    // ---- mapping ----
    private static BookSummaryDto ToSummary(Book b, string currency)
    {
        var (price, priceMinor, cur, symbol) = ResolvePrice(b, currency);
        return new()
        {
            Id = b.Id, Slug = b.Slug, Title = b.Title, Author = b.Author,
            ShortDescription = b.ShortDescription, Language = b.Language, Image = b.Image,
            BackImage = b.BackImage,
            SpineImage = b.SpineImage,
            Price = price, PriceMinor = priceMinor, Currency = cur, CurrencySymbol = symbol,
            Availability = b.Availability, Stock = b.Stock, TrackInventory = b.TrackInventory,
            Category = b.CategoryId, Series = b.Series, Featured = b.Featured, Type = b.Type
        };
    }

    private static BookDetailDto ToDetail(Book b, string currency)
    {
        var (price, priceMinor, cur, symbol) = ResolvePrice(b, currency);
        return new()
        {
            Id = b.Id, Slug = b.Slug, Title = b.Title, Author = b.Author,
            ShortDescription = b.ShortDescription, Language = b.Language, Image = b.Image,
            BackImage = b.BackImage,
            SpineImage = b.SpineImage,
            Price = price, PriceMinor = priceMinor, Currency = cur, CurrencySymbol = symbol,
            Availability = b.Availability, Stock = b.Stock, TrackInventory = b.TrackInventory,
            Category = b.CategoryId, Series = b.Series, Featured = b.Featured, Type = b.Type,
        Description = b.Description, Publisher = b.Publisher, Isbn10 = b.Isbn10, Isbn13 = b.Isbn13,
        Edition = b.Edition, Pages = b.Pages, Binding = b.Binding, CategoryPath = b.CategoryPath,
        Collection = b.Collection, SeriesCode = b.SeriesCode, Mrp = b.Mrp, Sku = b.Sku,
        ProductCode = b.ProductCode, ShippingNote = b.ShippingNote, Images = b.Images,
        Editions = b.Editions.Select(e => new EditionDto
        {
            Id = e.EditionKey, Slug = e.Slug, Title = e.Title, Language = e.Language
        }).ToList()
        };
    }

    // Only INR and USD are supported; anything else (or null) falls back to INR.
    private static string NormalizeCurrency(string? currency)
        => string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase) ? "USD" : "INR";

    // Returns (majorPrice, minorPrice, currencyCode, symbol) for the requested currency.
    // If USD is requested but the book has no USD price set, falls back to the INR price
    // so the storefront always has something to display.
    private static (decimal, int, string, string) ResolvePrice(Book b, string currency)
    {
        if (currency == "USD" && b.PriceMinorUsd is int usdMinor)
            return (b.PriceUsd ?? usdMinor / 100m, usdMinor, "USD", "$");
        return (b.Price, b.PriceMinor, "INR", "₹");
    }

    // "price-asc" style values arrive lowercase; enums like "preorder" need PascalCase for Enum.TryParse.
    private static string ToPascal(string value)
        => string.IsNullOrEmpty(value) ? value : char.ToUpper(value[0]) + value[1..];
}
