using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>Admin CRUD + inventory for eStore products. Deletes are soft (status = deleted).</summary>
public interface IEstoreAdminProductService
{
    Task<PagedResult<EstoreProductDetailDto>> ListAsync(int page, int pageSize, string? q, string? status, CancellationToken ct = default);
    Task<EstoreProductDetailDto> GetAsync(string id, CancellationToken ct = default);
    Task<EstoreProductDetailDto> UpsertAsync(string actor, EstoreProductUpsertRequest req, CancellationToken ct = default);
    Task DeleteAsync(string actor, string id, CancellationToken ct = default);
    Task<EstoreProductDetailDto> AdjustInventoryAsync(string actor, EstoreInventoryRequest req, CancellationToken ct = default);
}

public class EstoreAdminProductService : IEstoreAdminProductService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public EstoreAdminProductService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    public async Task<PagedResult<EstoreProductDetailDto>> ListAsync(int page, int pageSize, string? q, string? status, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.EstoreProducts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ProductStatus>(status, true, out var st))
            query = query.Where(p => p.Status == st);
        else
            query = query.Where(p => p.Status != ProductStatus.Deleted);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(t) || p.Brand.ToLower().Contains(t) || p.Id.ToLower().Contains(t));
        }

        var total = await query.CountAsync(ct);
        var raw = await query.OrderByDescending(p => p.UpdatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<EstoreProductDetailDto>
        {
            Items = raw.Select(ToDetail).ToList(), Page = page, PageSize = pageSize, TotalItems = total
        };
    }

    public async Task<EstoreProductDetailDto> GetAsync(string id, CancellationToken ct = default)
    {
        var p = await _db.EstoreProducts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw AppException.NotFound("Product not found.");
        return ToDetail(p);
    }

    public async Task<EstoreProductDetailDto> UpsertAsync(string actor, EstoreProductUpsertRequest req, CancellationToken ct = default)
    {
        // Slug must be unique across eStore products (excluding this one on update).
        var slugTaken = await _db.EstoreProducts.AnyAsync(p => p.Slug == req.Slug && p.Id != (req.Id ?? ""), ct);
        if (slugTaken) throw AppException.Conflict("SLUG_EXISTS", $"An eStore product with slug \"{req.Slug}\" already exists.");

        EstoreProduct product;
        bool isNew = string.IsNullOrWhiteSpace(req.Id);
        if (isNew)
        {
            product = new EstoreProduct { Id = Guid.NewGuid().ToString() };
            _db.EstoreProducts.Add(product);
        }
        else
        {
            product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == req.Id, ct)
                ?? throw AppException.NotFound("Product not found.");
        }

        product.Slug = req.Slug;
        product.Name = req.Name;
        product.ShortDescription = req.ShortDescription;
        product.Description = req.Description;
        product.Brand = req.Brand;
        product.CategoryId = req.Category;
        product.CategoryPath = req.CategoryPath ?? new();
        product.Collection = req.Collection;
        product.Currency = req.Currency;
        product.Price = req.Price;
        product.PriceMinor = req.PriceMinor;
        product.PriceUsd = req.PriceUsd;
        product.PriceMinorUsd = req.PriceMinorUsd;
        product.Mrp = req.Mrp;
        product.Sku = req.Sku;
        product.ProductCode = req.ProductCode;
        product.Availability = req.Availability;
        product.Stock = req.Stock;
        product.TrackInventory = req.TrackInventory;
        product.ShippingNote = req.ShippingNote;
        product.Image = req.Image;
        product.BackImage = req.BackImage;
        product.Images = req.Images ?? new();
        product.Status = req.Status;
        product.Featured = req.Featured;
        product.SearchText = $"{req.Name} {req.Brand} {req.Collection}".Trim().ToLowerInvariant();
        product.UpdatedAt = DateTime.UtcNow;
        product.DeletedAt = req.Status == ProductStatus.Deleted ? DateTime.UtcNow : null;

        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, isNew ? "estore.product.created" : "estore.product.updated", $"estore-products/{product.Id}", new { product.Name }, ct);
        return ToDetail(product);
    }

    public async Task DeleteAsync(string actor, string id, CancellationToken ct = default)
    {
        var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw AppException.NotFound("Product not found.");
        product.Status = ProductStatus.Deleted;
        product.DeletedAt = DateTime.UtcNow;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "estore.product.deleted", $"estore-products/{id}", null, ct);
    }

    public async Task<EstoreProductDetailDto> AdjustInventoryAsync(string actor, EstoreInventoryRequest req, CancellationToken ct = default)
    {
        var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == req.ProductId, ct)
            ?? throw AppException.NotFound("Product not found.");

        var current = product.Stock ?? 0;
        var newStock = req.SetTo ?? (current + req.Delta);
        if (newStock < 0) newStock = 0;
        product.Stock = newStock;
        product.TrackInventory = true;
        product.Availability = newStock > 0 ? Availability.Available : Availability.Unavailable;
        product.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "estore.inventory.adjusted", $"estore-products/{product.Id}", new { newStock }, ct);
        return ToDetail(product);
    }

    private static EstoreProductDetailDto ToDetail(EstoreProduct p) => new()
    {
        Id = p.Id, Slug = p.Slug, Name = p.Name, ShortDescription = p.ShortDescription, Brand = p.Brand,
        Image = p.Image, BackImage = p.BackImage,
        Price = p.Price, PriceMinor = p.PriceMinor, PriceUsd = p.PriceUsd, PriceMinorUsd = p.PriceMinorUsd,
        Currency = p.Currency, CurrencySymbol = p.Currency == "USD" ? "$" : "₹",
        Availability = p.Availability, Stock = p.Stock, TrackInventory = p.TrackInventory,
        Category = p.CategoryId, Featured = p.Featured,
        Description = p.Description, CategoryPath = p.CategoryPath, Collection = p.Collection,
        Mrp = p.Mrp, Sku = p.Sku, ProductCode = p.ProductCode, ShippingNote = p.ShippingNote, Images = p.Images
    };
}
