using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Admin;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Dtos.Common;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IAdminProductService
{
    Task<PagedResult<BookDetailDto>> ListAsync(int page, int pageSize, string? q, string? status, CancellationToken ct = default);
    Task<BookDetailDto> GetAsync(string id, CancellationToken ct = default);
    Task<BookDetailDto> UpsertAsync(string actor, AdminBookUpsertRequest req, CancellationToken ct = default);
    Task UnpublishAsync(string actor, string id, CancellationToken ct = default); // soft delete
    Task<InventoryLog> AdjustInventoryAsync(string actor, InventoryAdjustRequest req, CancellationToken ct = default);

    /// <summary>Upload a spine photo for a book and save its URL on the book. Returns the updated book.</summary>
    Task<BookDetailDto> SetSpineImageAsync(string actor, string id, Microsoft.AspNetCore.Http.IFormFile file, CancellationToken ct = default);
}

/// <summary>Admin product CRUD and inventory adjustments. Deletes are soft (status = deleted).</summary>
public class AdminProductService : IAdminProductService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IUploadService _uploads;
    public AdminProductService(AppDbContext db, IAuditService audit, IUploadService uploads) { _db = db; _audit = audit; _uploads = uploads; }

    public async Task<PagedResult<BookDetailDto>> ListAsync(int page, int pageSize, string? q, string? status, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = _db.Books.AsNoTracking().Include(b => b.Editions).AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ProductStatus>(Cap(status), true, out var st))
            query = query.Where(b => b.Status == st);
        else
            query = query.Where(b => b.Status != ProductStatus.Deleted); // hide soft-deleted by default

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.ToLower();
            query = query.Where(b => b.Title.ToLower().Contains(term) || b.Author.ToLower().Contains(term) || b.Id.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(b => b.UpdatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new PagedResult<BookDetailDto>
        {
            Items = items.Select(Map).ToList(), Page = page, PageSize = pageSize, TotalItems = total
        };
    }

    public async Task<BookDetailDto> GetAsync(string id, CancellationToken ct = default)
    {
        var book = await _db.Books.AsNoTracking().Include(b => b.Editions).FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw AppException.NotFound("Product not found.");
        return Map(book);
    }

    public async Task<BookDetailDto> UpsertAsync(string actor, AdminBookUpsertRequest req, CancellationToken ct = default)
    {
        // Guard the digital storage path exactly as the storefront does.
        if (!string.IsNullOrEmpty(req.DigitalStoragePath) &&
            (!req.DigitalStoragePath.StartsWith("private-purchases/") || req.DigitalStoragePath.Contains("..")))
            throw AppException.Validation("Invalid digital storage path.");

        // The category must exist.
        var categoryExists = await _db.Categories.AnyAsync(c => c.Id == req.Category, ct);
        if (!categoryExists) throw AppException.Validation("Unknown category.");

        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == req.Id, ct);
        var isNew = book is null;
        book ??= new Book { Id = req.Id, CreatedAt = DateTime.UtcNow };

        book.Slug = req.Slug; book.Title = req.Title; book.ShortDescription = req.ShortDescription;
        book.Description = req.Description; book.Author = req.Author; book.Publisher = req.Publisher;
        book.Isbn10 = req.Isbn10; book.Isbn13 = req.Isbn13; book.Edition = req.Edition; book.Pages = req.Pages;
        book.Binding = req.Binding; book.Type = req.Type; book.CategoryId = req.Category;
        book.CategoryPath = req.CategoryPath; book.Collection = req.Collection; book.Series = req.Series;
        book.SeriesCode = req.SeriesCode; book.Language = req.Language; book.Currency = req.Currency;
        book.Price = req.Price; book.PriceMinor = req.PriceMinor;
        book.PriceUsd = req.PriceUsd; book.PriceMinorUsd = req.PriceMinorUsd;
        book.Mrp = req.Mrp; book.Sku = req.Sku;
        book.ProductCode = req.ProductCode; book.Availability = req.Availability; book.Stock = req.Stock;
        book.TrackInventory = req.TrackInventory; book.ShippingNote = req.ShippingNote;
        book.SourceImages = req.SourceImages; book.Image = req.Image; book.BackImage = req.BackImage; book.SpineImage = req.SpineImage; book.Images = req.Images;
        book.Status = req.Status; book.Featured = req.Featured; book.SearchText = req.SearchText;
        book.SourceUrl = req.SourceUrl; book.DigitalStoragePath = req.DigitalStoragePath;
        book.UpdatedAt = DateTime.UtcNow;
        book.DeletedAt = req.Status == ProductStatus.Deleted ? DateTime.UtcNow : null;

        if (isNew) _db.Books.Add(book);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "product.saved", $"products/{book.Id}", new { book.Title, status = book.Status.ToString() }, ct);
        return Map(book);
    }

    public async Task UnpublishAsync(string actor, string id, CancellationToken ct = default)
    {
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw AppException.NotFound("Product not found.");
        book.Status = ProductStatus.Deleted;
        book.DeletedAt = DateTime.UtcNow;
        book.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "product.unpublished", $"products/{id}", null, ct);
    }

    public async Task<InventoryLog> AdjustInventoryAsync(string actor, InventoryAdjustRequest req, CancellationToken ct = default)
    {
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == req.BookId, ct)
            ?? throw AppException.NotFound("Product not found.");
        if (!book.TrackInventory) throw AppException.Validation("This product does not track inventory.");

        var newStock = (book.Stock ?? 0) + req.Delta;
        if (newStock < 0) throw AppException.Validation("Adjustment would make stock negative.");
        book.Stock = newStock;
        book.UpdatedAt = DateTime.UtcNow;

        var log = new InventoryLog { BookId = book.Id, Delta = req.Delta, Reason = req.Reason, Actor = actor };
        _db.InventoryLogs.Add(log);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "inventory.adjusted", $"products/{book.Id}", new { req.Delta, book.Stock }, ct);
        return log;
    }

    private static string Cap(string v) => string.IsNullOrEmpty(v) ? v : char.ToUpper(v[0]) + v[1..];

    private static BookDetailDto Map(Book b) => new()
    {
        Id = b.Id, Slug = b.Slug, Title = b.Title, Author = b.Author, ShortDescription = b.ShortDescription,
        Language = b.Language, Image = b.Image, BackImage = b.BackImage, SpineImage = b.SpineImage, Price = b.Price, PriceMinor = b.PriceMinor,
        PriceUsd = b.PriceUsd, PriceMinorUsd = b.PriceMinorUsd, Currency = b.Currency,
        Availability = b.Availability, Stock = b.Stock, TrackInventory = b.TrackInventory, Category = b.CategoryId,
        Series = b.Series, Featured = b.Featured, Type = b.Type, Description = b.Description, Publisher = b.Publisher,
        Isbn10 = b.Isbn10, Isbn13 = b.Isbn13, Edition = b.Edition, Pages = b.Pages, Binding = b.Binding,
        CategoryPath = b.CategoryPath, Collection = b.Collection, SeriesCode = b.SeriesCode, Mrp = b.Mrp,
        Sku = b.Sku, ProductCode = b.ProductCode, ShippingNote = b.ShippingNote, Images = b.Images,
        Editions = b.Editions.Select(e => new EditionDto { Id = e.EditionKey, Slug = e.Slug, Title = e.Title, Language = e.Language }).ToList()
    };

    public async Task<BookDetailDto> SetSpineImageAsync(string actor, string id, Microsoft.AspNetCore.Http.IFormFile file, CancellationToken ct = default)
    {
        var book = await _db.Books.Include(b => b.Editions).FirstOrDefaultAsync(b => b.Id == id, ct)
            ?? throw AppException.NotFound("Product not found.");

        var upload = await _uploads.SaveImageAsync(file, ct);
        book.SpineImage = upload.Url;
        book.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await _audit.WriteAsync(actor, "product.spine.uploaded", $"products/{book.Id}", new { book.Id, book.SpineImage });
        return Map(book);
    }
}
