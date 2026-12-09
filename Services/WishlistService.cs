using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IWishlistService
{
    Task<IReadOnlyList<BookSummaryDto>> GetAsync(string userId, CancellationToken ct = default);
    Task<bool> ToggleAsync(string userId, string bookId, CancellationToken ct = default); // returns new "is-saved" state
    Task RemoveAsync(string userId, string bookId, CancellationToken ct = default);
}

public class WishlistService : IWishlistService
{
    private readonly AppDbContext _db;
    public WishlistService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<BookSummaryDto>> GetAsync(string userId, CancellationToken ct = default)
        => await _db.WishlistItems.AsNoTracking()
            .Where(w => w.UserId == userId)
            .Join(_db.Books.Where(b => b.Status == ProductStatus.Published),
                  w => w.BookId, b => b.Id, (w, b) => b)
            .Select(b => new BookSummaryDto
            {
                Id = b.Id, Slug = b.Slug, Title = b.Title, Author = b.Author,
                ShortDescription = b.ShortDescription, Language = b.Language, Image = b.Image,
                Price = b.Price, PriceMinor = b.PriceMinor, Currency = b.Currency,
                Availability = b.Availability, Stock = b.Stock, TrackInventory = b.TrackInventory,
                Category = b.CategoryId, Series = b.Series, Featured = b.Featured, Type = b.Type
            }).ToListAsync(ct);

    public async Task<bool> ToggleAsync(string userId, string bookId, CancellationToken ct = default)
    {
        var existing = await _db.WishlistItems.FirstOrDefaultAsync(w => w.UserId == userId && w.BookId == bookId, ct);
        if (existing is not null)
        {
            _db.WishlistItems.Remove(existing);
            await _db.SaveChangesAsync(ct);
            return false;
        }

        var exists = await _db.Books.AnyAsync(b => b.Id == bookId && b.Status == ProductStatus.Published, ct);
        if (!exists) throw AppException.NotFound("Product not found.");

        _db.WishlistItems.Add(new WishlistItem { UserId = userId, BookId = bookId });
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task RemoveAsync(string userId, string bookId, CancellationToken ct = default)
    {
        await _db.WishlistItems.Where(w => w.UserId == userId && w.BookId == bookId).ExecuteDeleteAsync(ct);
    }
}
