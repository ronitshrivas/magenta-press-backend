using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface ICartService
{
    Task<CartDto> GetAsync(string userId, CancellationToken ct = default);
    Task<CartDto> AddAsync(string userId, AddToCartRequest req, CancellationToken ct = default);
    Task<CartDto> UpdateAsync(string userId, string bookId, int quantity, CancellationToken ct = default);
    Task<CartDto> RemoveAsync(string userId, string bookId, CancellationToken ct = default);
    Task ClearAsync(string userId, CancellationToken ct = default);
}

/// <summary>
/// Server-side cart. Prices are never taken from the client; every read re-resolves the line
/// price from the live catalogue, and quantities are validated against stock on write.
/// </summary>
public class CartService : ICartService
{
    private readonly AppDbContext _db;
    public CartService(AppDbContext db) => _db = db;

    public async Task<CartDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.CartItems.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Join(_db.Books, c => c.BookId, b => b.Id, (c, b) => new { c, b })
            .ToListAsync(ct);

        var lines = rows
            .Where(r => r.b.Status == ProductStatus.Published)
            .Select(r => ToLine(r.b, r.c.Quantity))
            .ToList();

        return new CartDto
        {
            Lines = lines,
            SubtotalMinor = lines.Sum(l => l.LineTotalMinor),
            ItemCount = lines.Sum(l => l.Quantity),
            Currency = "INR"
        };
    }

    public async Task<CartDto> AddAsync(string userId, AddToCartRequest req, CancellationToken ct = default)
    {
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == req.BookId && b.Status == ProductStatus.Published, ct)
            ?? throw AppException.NotFound("Product not found.");

        var existing = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.BookId == req.BookId, ct);
        var newQty = (existing?.Quantity ?? 0) + req.Quantity;

        if (!CommerceRules.ValidQuantity(newQty, book.Stock, book.TrackInventory))
            throw AppException.Validation($"Quantity must be 1-{CommerceRules.MaxQuantityPerLine} and within available stock.");

        if (existing is null)
            _db.CartItems.Add(new CartItem { UserId = userId, BookId = req.BookId, Quantity = req.Quantity });
        else
            existing.Quantity = newQty;

        await _db.SaveChangesAsync(ct);
        return await GetAsync(userId, ct);
    }

    public async Task<CartDto> UpdateAsync(string userId, string bookId, int quantity, CancellationToken ct = default)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.BookId == bookId, ct)
            ?? throw AppException.NotFound("Item not in cart.");
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw AppException.NotFound("Product not found.");

        if (!CommerceRules.ValidQuantity(quantity, book.Stock, book.TrackInventory))
            throw AppException.Validation($"Quantity must be 1-{CommerceRules.MaxQuantityPerLine} and within available stock.");

        item.Quantity = quantity;
        await _db.SaveChangesAsync(ct);
        return await GetAsync(userId, ct);
    }

    public async Task<CartDto> RemoveAsync(string userId, string bookId, CancellationToken ct = default)
    {
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.BookId == bookId, ct);
        if (item is not null)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
        return await GetAsync(userId, ct);
    }

    public async Task ClearAsync(string userId, CancellationToken ct = default)
    {
        await _db.CartItems.Where(c => c.UserId == userId).ExecuteDeleteAsync(ct);
    }

    internal static CartLineDto ToLine(Book b, int qty) => new()
    {
        BookId = b.Id, Quantity = qty, Title = b.Title, Author = b.Author, Type = b.Type,
        Slug = b.Slug, Image = b.Image, PriceMinor = b.PriceMinor, Currency = b.Currency,
        Language = b.Language, Availability = b.Availability
    };
}
