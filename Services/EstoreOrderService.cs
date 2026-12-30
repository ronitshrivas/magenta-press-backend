using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IEstoreOrderService
{
    Task<MagentaPress.Dtos.Commerce.QuoteDto> QuoteAsync(string userId, string? pincode, string? country, string? currency, CancellationToken ct = default);
    Task<EstoreOrderDto> CheckoutAsync(string userId, string email, EstoreCheckoutRequest req, CancellationToken ct = default);
    Task<IReadOnlyList<EstoreOrderDto>> ListAsync(string userId, CancellationToken ct = default);
    Task<EstoreOrderDto> GetAsync(string userId, string orderId, CancellationToken ct = default);
    Task<EstoreOrderDto> RequestCancellationAsync(string userId, string orderId, CancellationToken ct = default);
    Task<EstoreOrderDto> RequestReturnAsync(string userId, string orderId, CancellationToken ct = default);
}

/// <summary>
/// eStore checkout + orders. Separate from the Magenta Press OrderService (its own tables), but
/// reuses the shared payment provider, shipping-zone service and commerce rules. No adjustment/refund
/// ledger in phase 1 — a plain cart -> order -> pay flow.
/// </summary>
public class EstoreOrderService : IEstoreOrderService
{
    private readonly AppDbContext _db;
    private readonly IPaymentProvider _payments;
    private readonly IShippingZoneService _zones;

    public EstoreOrderService(AppDbContext db, IPaymentProvider payments, IShippingZoneService zones)
    { _db = db; _payments = payments; _zones = zones; }

    public async Task<EstoreOrderDto> CheckoutAsync(string userId, string email, EstoreCheckoutRequest req, CancellationToken ct = default)
    {
        var address = await ResolveAddressAsync(userId, req, ct);

        var isDomestic = CommerceRules.IsDomestic(address.Country);
        // (Pincode serviceability for domestic orders is handled by the shipping zone resolve below.)

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // Load the cart with live products, tracked for stock updates.
            var cart = await _db.EstoreCartItems
                .Where(c => c.UserId == userId)
                .Join(_db.EstoreProducts, c => c.ProductId, p => p.Id, (c, p) => new { c.Quantity, Product = p })
                .ToListAsync(ct);
            if (cart.Count == 0) throw AppException.Validation("Your cart is empty.");

            var orderCurrency = CommerceRules.CurrencyForCountry(address.Country);

            var order = new EstoreOrder
            {
                UserId = userId,
                Email = email,
                Currency = orderCurrency,
                Status = OrderStatus.PaymentPending,
                PaymentStatus = PaymentStatus.Pending,
                Address = new OrderAddress
                {
                    FullName = address.FullName, Phone = address.Phone, Line1 = address.Line1,
                    Line2 = address.Line2, City = address.City, State = address.State,
                    Pincode = address.Pincode, Country = address.Country
                }
            };

            var subtotal = 0;
            foreach (var row in cart)
            {
                var p = row.Product;
                if (p.Status != ProductStatus.Published)
                    throw AppException.Conflict("UNAVAILABLE", $"'{p.Name}' is no longer available.");
                if (!CommerceRules.ValidQuantity(row.Quantity, p.Stock, p.TrackInventory))
                    throw AppException.Conflict("OUT_OF_STOCK", $"'{p.Name}' is not available in the requested quantity.");

                var unitMinor = CommerceRules.UnitPriceMinorFor(orderCurrency, p.PriceMinor, p.PriceMinorUsd);
                subtotal += unitMinor * row.Quantity;

                order.Items.Add(new EstoreOrderItem
                {
                    ProductId = p.Id, Name = p.Name, Brand = p.Brand, Slug = p.Slug, Image = p.Image,
                    Quantity = row.Quantity, PriceMinor = unitMinor, Currency = orderCurrency
                });

                // Reserve stock for tracked inventory.
                if (p.TrackInventory && p.Stock is int stock)
                    p.Stock = stock - row.Quantity;
            }

            order.InventoryReserved = cart.Any(c => c.Product.TrackInventory);
            order.SubtotalMinor = subtotal;

            var shippingZone = await _zones.ResolveAsync(address.Country, orderCurrency, subtotal, ct);
            if (!shippingZone.Serviceable)
                throw AppException.Validation($"We do not currently ship to {address.Country}.");
            order.ShippingMinor = shippingZone.ShippingMinor;
            order.TotalMinor = order.SubtotalMinor + order.ShippingMinor;

            // Start payment via the shared provider. CCAvenue/Razorpay return Pending (confirmed later);
            // the stub/test provider returns Succeeded immediately.
            var payment = await _payments.ChargeAsync(MapToPaymentOrder(order), ct);
            order.PaymentStatus = payment.Status;
            order.PaymentProvider = payment.Provider;
            order.PaymentReference = payment.Reference ?? order.Id;
            if (payment.Status == PaymentStatus.Succeeded)
                order.Status = OrderStatus.Confirmed;

            order.StatusHistory.Add(new EstoreOrderStatusHistory
            {
                From = OrderStatus.PaymentPending, To = order.Status, Actor = "system"
            });

            _db.EstoreOrders.Add(order);

            // Empty the cart now that it has become an order.
            var cartRows = await _db.EstoreCartItems.Where(c => c.UserId == userId).ToListAsync(ct);
            _db.EstoreCartItems.RemoveRange(cartRows);

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ToDto(order);
        });
    }

    public async Task<IReadOnlyList<EstoreOrderDto>> ListAsync(string userId, CancellationToken ct = default)
    {
        var orders = await _db.EstoreOrders.AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(ct);
        return orders.Select(ToDto).ToList();
    }

    public async Task<EstoreOrderDto> GetAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.EstoreOrders.AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        return ToDto(order);
    }

    public async Task<MagentaPress.Dtos.Commerce.QuoteDto> QuoteAsync(string userId, string? pincode, string? country, string? currency, CancellationToken ct = default)
    {
        var cart = await _db.EstoreCartItems.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Join(_db.EstoreProducts, c => c.ProductId, p => p.Id, (c, p) => new { c.Quantity, Product = p })
            .ToListAsync(ct);

        var destCountry = string.IsNullOrWhiteSpace(country) ? "IN" : country!;
        var cur = string.IsNullOrWhiteSpace(currency) ? CommerceRules.CurrencyForCountry(destCountry) : currency!;

        var subtotal = cart.Where(c => c.Product.Status == ProductStatus.Published)
            .Sum(c => CommerceRules.UnitPriceMinorFor(cur, c.Product.PriceMinor, c.Product.PriceMinorUsd) * c.Quantity);

        var zone = await _zones.ResolveAsync(destCountry, cur, subtotal, ct);

        return new MagentaPress.Dtos.Commerce.QuoteDto
        {
            SubtotalMinor = subtotal,
            ShippingMinor = zone.ShippingMinor,
            TotalMinor = subtotal + zone.ShippingMinor,
            Currency = cur,
            PincodeServiceable = zone.Serviceable,
            DeliveryEstimate = zone.DeliveryEstimate ?? ""
        };
    }

    public async Task<EstoreOrderDto> RequestCancellationAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.EstoreOrders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        if (order.Status is OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Cancelled)
            throw AppException.Conflict("NOT_CANCELLABLE", "This order can no longer be cancelled.");
        order.CancellationStatus = RequestStatus.Requested;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    public async Task<EstoreOrderDto> RequestReturnAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.EstoreOrders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        if (order.Status != OrderStatus.Delivered)
            throw AppException.Conflict("NOT_RETURNABLE", "Only delivered orders can be returned.");
        order.ReturnStatus = RequestStatus.Requested;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    // ---- helpers ----

    // The shared IPaymentProvider.ChargeAsync wants a Magenta Press Order; map the minimal fields it uses
    // (Id, TotalMinor, Currency, Email) so CCAvenue/Razorpay can build their request against the eStore order id.
    private static Order MapToPaymentOrder(EstoreOrder o) => new()
    {
        Id = o.Id, Email = o.Email, TotalMinor = o.TotalMinor, Currency = o.Currency,
        Address = o.Address
    };

    private async Task<Address> ResolveAddressAsync(string userId, EstoreCheckoutRequest req, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(req.AddressId))
            return await _db.Addresses.FirstOrDefaultAsync(a => a.Id == req.AddressId && a.UserId == userId, ct)
                ?? throw AppException.NotFound("Address not found.");

        if (req.Address is not null)
            return new Address
            {
                UserId = userId, FullName = req.Address.FullName, Phone = req.Address.Phone,
                Line1 = req.Address.Line1, Line2 = req.Address.Line2, City = req.Address.City,
                State = req.Address.State, Pincode = req.Address.Pincode, Country = req.Address.Country
            };

        throw AppException.Validation("A shipping address is required.");
    }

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
}
