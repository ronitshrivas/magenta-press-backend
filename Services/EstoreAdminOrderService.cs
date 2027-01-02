using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>Admin management of eStore orders: list, view, and status/tracking updates (restores stock on cancel).</summary>
public interface IEstoreAdminOrderService
{
    Task<IReadOnlyList<EstoreOrderDto>> ListAsync(string? status, int limit, CancellationToken ct = default);
    Task<EstoreOrderDto> GetAsync(string id, CancellationToken ct = default);
    Task<EstoreOrderDto> PatchAsync(string actor, string id, EstoreAdminOrderPatchRequest patch, CancellationToken ct = default);

    /// <summary>
    /// Permanently delete an eStore order and its child rows (items, status history cascade).
    /// Refused for orders that have been paid. Restores any reserved stock before deleting.
    /// </summary>
    Task DeleteAsync(string actor, string id, CancellationToken ct = default);
}

public class EstoreAdminOrderService : IEstoreAdminOrderService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public EstoreAdminOrderService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    public async Task<IReadOnlyList<EstoreOrderDto>> ListAsync(string? status, int limit, CancellationToken ct = default)
    {
        var query = _db.EstoreOrders.AsNoTracking().Include(o => o.Items).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(Pascal(status), true, out var st))
            query = query.Where(o => o.Status == st);
        var orders = await query.OrderByDescending(o => o.CreatedAt).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
        return orders.Select(ToDto).ToList();
    }

    public async Task<EstoreOrderDto> GetAsync(string id, CancellationToken ct = default)
    {
        var order = await _db.EstoreOrders.AsNoTracking().Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw AppException.NotFound("Order not found.");
        return ToDto(order);
    }

    public async Task<EstoreOrderDto> PatchAsync(string actor, string id, EstoreAdminOrderPatchRequest patch, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var order = await _db.EstoreOrders.Include(o => o.Items).Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.Id == id, ct)
                ?? throw AppException.NotFound("Order not found.");

            if (patch.Status is OrderStatus to)
            {
                if (!CommerceRules.CanTransitionOrder(order.Status, to))
                    throw AppException.Conflict("INVALID_TRANSITION", $"Cannot move an order from {order.Status} to {to}.");
                if (to == OrderStatus.Confirmed && order.PaymentStatus != PaymentStatus.Succeeded)
                    throw AppException.Conflict("PAYMENT_REQUIRED", "Payment must succeed before confirming the order.");

                // Restore reserved stock on cancellation.
                if (to == OrderStatus.Cancelled && order.InventoryReserved)
                {
                    foreach (var item in order.Items)
                    {
                        var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == item.ProductId, ct);
                        if (product is { TrackInventory: true })
                            product.Stock = (product.Stock ?? 0) + item.Quantity;
                    }
                    order.InventoryReserved = false;
                }

                order.StatusHistory.Add(new EstoreOrderStatusHistory { From = order.Status, To = to, Actor = actor });
                order.Status = to;
            }

            if (patch.TrackingCode is not null) order.TrackingCode = patch.TrackingCode;
            if (patch.CancellationStatus is not null) order.CancellationStatus = patch.CancellationStatus;
            if (patch.ReturnStatus is not null) order.ReturnStatus = patch.ReturnStatus;
            order.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _audit.WriteAsync(actor, "estore.order.updated", $"estore-orders/{order.Id}",
                new { patch.Status, patch.TrackingCode }, ct);
            return ToDto(order);
        });
    }

    private static string Pascal(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];

    private static EstoreOrderDto ToDto(EstoreOrder o) => new()
    {
        Id = o.Id, Email = o.Email,
        Items = o.Items.Select(i => new EstoreOrderItemDto
        {
            ProductId = i.ProductId, Name = i.Name, Brand = i.Brand, Slug = i.Slug, Image = i.Image,
            Quantity = i.Quantity, PriceMinor = i.PriceMinor
        }).ToList(),
        SubtotalMinor = o.SubtotalMinor, ShippingMinor = o.ShippingMinor, TotalMinor = o.TotalMinor,
        Currency = o.Currency, Status = o.Status, PaymentStatus = o.PaymentStatus,
        PaymentProvider = o.PaymentProvider, PaymentReference = o.PaymentReference,
        Address = new AddressDto
        {
            FullName = o.Address.FullName, Phone = o.Address.Phone, Line1 = o.Address.Line1,
            Line2 = o.Address.Line2, City = o.Address.City, State = o.Address.State,
            Pincode = o.Address.Pincode, Country = o.Address.Country
        },
        TrackingCode = o.TrackingCode, CancellationStatus = o.CancellationStatus, ReturnStatus = o.ReturnStatus,
        CreatedAt = o.CreatedAt
    };

    public async Task DeleteAsync(string actor, string id, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var order = await _db.EstoreOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id, ct)
                ?? throw AppException.NotFound("Order not found.");

            // Protect financial history: never hard-delete an order where money changed hands.
            if (order.PaymentStatus == PaymentStatus.Succeeded || order.PaymentStatus == PaymentStatus.Refunded)
            {
                throw AppException.Conflict("ORDER_PAID",
                    "This order involved a payment and cannot be deleted. Cancel it instead.");
            }

            // Return any reserved stock so it isn't silently lost.
            if (order.InventoryReserved)
            {
                foreach (var item in order.Items)
                {
                    var product = await _db.EstoreProducts.FirstOrDefaultAsync(p => p.Id == item.ProductId, ct);
                    if (product is { TrackInventory: true })
                        product.Stock = (product.Stock ?? 0) + item.Quantity;
                }
            }

            _db.EstoreOrders.Remove(order); // items + status history cascade
            await _db.SaveChangesAsync(ct);

            await _audit.WriteAsync(actor, "estore.order.deleted", $"estore-orders/{order.Id}",
                new { order.Id, order.Email, order.TotalMinor, order.Currency, order.Status });

            await tx.CommitAsync(ct);
        });
    }
}
