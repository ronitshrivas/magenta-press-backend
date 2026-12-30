using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>Public, read-only eStore catalogue (fully separate from the Magenta Press book catalogue).</summary>
public interface IEstoreCatalogueService
{
    Task<PagedResult<EstoreProductSummaryDto>> ListAsync(EstoreCatalogueQuery query, CancellationToken ct = default);
    Task<EstoreProductDetailDto> GetBySlugAsync(string slug, string? currency, CancellationToken ct = default);
    Task<IReadOnlyList<EstoreProductSummaryDto>> FeaturedAsync(int limit, string? currency, CancellationToken ct = default);
    Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken ct = default);
}

public class EstoreCatalogueService : IEstoreCatalogueService
{
    private readonly AppDbContext _db;
    public EstoreCatalogueService(AppDbContext db) => _db = db;

    private IQueryable<EstoreProduct> Published()
        => _db.EstoreProducts.AsNoTracking().Where(p => p.Status == ProductStatus.Published && p.DeletedAt == null);

    public async Task<PagedResult<EstoreProductSummaryDto>> ListAsync(EstoreCatalogueQuery query, CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = Published();

        if (!string.IsNullOrWhiteSpace(query.Category))
            q = q.Where(p => p.CategoryId == query.Category);

        if (!string.IsNullOrWhiteSpace(query.Availability) &&
            Enum.TryParse<Availability>(ToPascal(query.Availability), true, out var avail))
            q = q.Where(p => p.Availability == avail);

        if (query.MaxPriceMinor is int maxPrice)
            q = q.Where(p => p.PriceMinor <= maxPrice);

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            foreach (var term in query.Q.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var t = term;
                q = q.Where(p =>
                    p.Name.ToLower().Contains(t) ||
                    p.Brand.ToLower().Contains(t) ||
                    p.Id.ToLower().Contains(t) ||
                    p.SearchText.ToLower().Contains(t));
            }
        }

        q = query.Sort switch
        {
            "price-asc"  => q.OrderBy(p => p.PriceMinor),
            "price-desc" => q.OrderByDescending(p => p.PriceMinor),
            "newest"     => q.OrderByDescending(p => p.CreatedAt),
            _             => q.OrderByDescending(p => p.Featured).ThenByDescending(p => p.CreatedAt)
        };

        var total = await q.CountAsync(ct);
        var cur = NormalizeCurrency(query.Currency);
        var raw = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var items = raw.Select(p => ToSummary(p, cur)).ToList();

        return new PagedResult<EstoreProductSummaryDto> { Items = items, Page = page, PageSize = pageSize, TotalItems = total };
    }

    public async Task<EstoreProductDetailDto> GetBySlugAsync(string slug, string? currency, CancellationToken ct = default)
    {
        var p = await Published().FirstOrDefaultAsync(x => x.Slug == slug, ct)
            ?? throw AppException.NotFound("Product not found.");
        return ToDetail(p, NormalizeCurrency(currency));
    }

    public async Task<IReadOnlyList<EstoreProductSummaryDto>> FeaturedAsync(int limit, string? currency, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 50);
        var cur = NormalizeCurrency(currency);
        var raw = await Published().Where(p => p.Featured)
            .OrderByDescending(p => p.CreatedAt).Take(limit).ToListAsync(ct);
        return raw.Select(p => ToSummary(p, cur)).ToList();
    }

    public async Task<IReadOnlyList<string>> CategoriesAsync(CancellationToken ct = default)
        => await Published().Select(p => p.CategoryId).Distinct().OrderBy(c => c).ToListAsync(ct);

    // ---- mapping / helpers ----
    private static string NormalizeCurrency(string? currency)
        => string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase) ? "USD" : "INR";

    private static (decimal price, int minor, string cur, string symbol) ResolvePrice(EstoreProduct p, string currency)
    {
        if (currency == "USD" && p.PriceMinorUsd is int usdMinor)
            return (p.PriceUsd ?? usdMinor / 100m, usdMinor, "USD", "$");
        return (p.Price, p.PriceMinor, "INR", "₹");
    }

    private static string ToPascal(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..].ToLower();

    private static EstoreProductSummaryDto ToSummary(EstoreProduct p, string currency)
    {
        var (price, minor, cur, symbol) = ResolvePrice(p, currency);
        return new()
        {
            Id = p.Id, Slug = p.Slug, Name = p.Name, ShortDescription = p.ShortDescription, Brand = p.Brand,
            Image = p.Image, BackImage = p.BackImage,
            Price = price, PriceMinor = minor, PriceUsd = p.PriceUsd, PriceMinorUsd = p.PriceMinorUsd,
            Currency = cur, CurrencySymbol = symbol,
            Availability = p.Availability, Stock = p.Stock, TrackInventory = p.TrackInventory,
            Category = p.CategoryId, Featured = p.Featured
        };
    }

    private static EstoreProductDetailDto ToDetail(EstoreProduct p, string currency)
    {
        var (price, minor, cur, symbol) = ResolvePrice(p, currency);
        return new()
        {
            Id = p.Id, Slug = p.Slug, Name = p.Name, ShortDescription = p.ShortDescription, Brand = p.Brand,
            Image = p.Image, BackImage = p.BackImage,
            Price = price, PriceMinor = minor, PriceUsd = p.PriceUsd, PriceMinorUsd = p.PriceMinorUsd,
            Currency = cur, CurrencySymbol = symbol,
            Availability = p.Availability, Stock = p.Stock, TrackInventory = p.TrackInventory,
            Category = p.CategoryId, Featured = p.Featured,
            Description = p.Description, CategoryPath = p.CategoryPath, Collection = p.Collection,
            Mrp = p.Mrp, Sku = p.Sku, ProductCode = p.ProductCode, ShippingNote = p.ShippingNote, Images = p.Images
        };
    }
}
