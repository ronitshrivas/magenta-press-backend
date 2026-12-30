using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IEstoreCartService
{
    Task<EstoreCartDto> GetAsync(string userId, CancellationToken ct = default);
    Task<EstoreCartDto> AddAsync(string userId, EstoreAddToCartRequest req, CancellationToken ct = default);
    Task<EstoreCartDto> UpdateAsync(string userId, string productId, int quantity, CancellationToken ct = default);
    Task<EstoreCartDto> RemoveAsync(string userId, string productId, CancellationToken ct = default);
    Task ClearAsync(string userId, CancellationToken ct = default);
}

/// <summary>Server-side eStore cart. Prices re-resolved from the live catalogue; quantities validated against stock.</summary>
public class EstoreCartService : IEstoreCartService
{
    private readonly AppDbContext _db;
    public EstoreCartService(AppDbContext db) => _db = db;

    public async Task<EstoreCartDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var rows = await _db.EstoreCartItems.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Join(_db.EstoreProducts, c => c.ProductId, p => p.Id, (c, p) => new { c, p })
            .ToListAsync(ct);

        var lines = rows
            .Where(r => r.p.Status == ProductStatus.Published)
            .Select(r => ToLine(r.p, r.c.Quantity))
            .ToList();

        return new EstoreCartDto
        {
            Lines = lines,
            SubtotalMinor = lines.Sum(l => l.LineTotalMinor),
            ItemCount = lines.Sum(l => l.Quantity),
            Currency = "INR"
        };
    }

    public async Task<EstoreCartDto> AddAsync(string userId, EstoreAddToCartRequest req, CancellationToken ct = default)
    {
        var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == req.ProductId && p.Status == ProductStatus.Published, ct)
            ?? throw AppException.NotFound("Product not found.");

        var existing = await _db.EstoreCartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == req.ProductId, ct);
        var newQty = (existing?.Quantity ?? 0) + req.Quantity;

        if (!CommerceRules.ValidQuantity(newQty, product.Stock, product.TrackInventory))
            throw AppException.Validation($"Quantity must be within available stock.");

        if (existing is null)
            _db.EstoreCartItems.Add(new EstoreCartItem { UserId = userId, ProductId = req.ProductId, Quantity = req.Quantity });
        else
            existing.Quantity = newQty;

        await _db.SaveChangesAsync(ct);
        return await GetAsync(userId, ct);
    }

    public async Task<EstoreCartDto> UpdateAsync(string userId, string productId, int quantity, CancellationToken ct = default)
    {
        var item = await _db.EstoreCartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId, ct)
            ?? throw AppException.NotFound("Item not in cart.");
        var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw AppException.NotFound("Product not found.");

        if (!CommerceRules.ValidQuantity(quantity, product.Stock, product.TrackInventory))
            throw AppException.Validation($"Quantity must be within available stock.");

        item.Quantity = quantity;
        await _db.SaveChangesAsync(ct);
        return await GetAsync(userId, ct);
    }

    public async Task<EstoreCartDto> RemoveAsync(string userId, string productId, CancellationToken ct = default)
    {
        var item = await _db.EstoreCartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId, ct);
        if (item is not null)
        {
            _db.EstoreCartItems.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
        return await GetAsync(userId, ct);
    }

    public async Task ClearAsync(string userId, CancellationToken ct = default)
    {
        var items = await _db.EstoreCartItems.Where(c => c.UserId == userId).ToListAsync(ct);
        _db.EstoreCartItems.RemoveRange(items);
        await _db.SaveChangesAsync(ct);
    }

    private static EstoreCartLineDto ToLine(EstoreProduct p, int qty) => new()
    {
        ProductId = p.Id, Quantity = qty, Name = p.Name, Brand = p.Brand, Slug = p.Slug,
        Image = p.Image, PriceMinor = p.PriceMinor, Currency = "INR", Availability = p.Availability
    };
}
