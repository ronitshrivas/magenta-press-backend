using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Email;

namespace MagentaPress.Services;

public interface IOrderService
{
    Task<QuoteDto> QuoteAsync(string userId, string? pincode, string? country, string? currency, CancellationToken ct = default);
    Task<OrderDto> CheckoutAsync(string userId, string email, CheckoutRequest req, CancellationToken ct = default);
    Task<IReadOnlyList<OrderDto>> ListForUserAsync(string userId, CancellationToken ct = default);
    Task<OrderDto> GetForUserAsync(string userId, string orderId, CancellationToken ct = default);
    Task<OrderDto> RequestCancellationAsync(string userId, string orderId, CancellationToken ct = default);
    Task<OrderDto> RequestReturnAsync(string userId, string orderId, CancellationToken ct = default);
}

/// <summary>
/// Server-authoritative checkout and order lifecycle. Pricing, shipping and stock are all
/// decided here from the catalogue and settings; the client supplies only intent (which
/// address to ship to). Stock reservation and order creation happen in one transaction.
/// </summary>
public class OrderService : IOrderService
{
    private readonly AppDbContext _db;
    private readonly IPaymentProvider _payments;
    private readonly StoreSettingsOptions _store;
    private readonly IAuditService _audit;
    private readonly IShippingZoneService _zones;
    private readonly IEmailSender _email;
    private readonly AdjustmentOptions _adjOpt;
    private readonly ILogger<OrderService> _log;

    public OrderService(AppDbContext db, IPaymentProvider payments, IOptions<StoreSettingsOptions> store, IAuditService audit, IShippingZoneService zones, IEmailSender email, IOptions<AdjustmentOptions> adjOpt, ILogger<OrderService> log)
    {
        _db = db;
        _payments = payments;
        _store = store.Value;
        _audit = audit;
        _zones = zones;
        _email = email;
        _adjOpt = adjOpt.Value;
        _log = log;
    }

    // Resolve active shipping settings: DB row if present, otherwise config defaults.
    private async Task<(int baseRate, int? threshold, bool anyPin, IReadOnlyCollection<string> pins, string estimate)>
        ShippingAsync(CancellationToken ct)
    {
        var row = await _db.ShippingSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (row is not null)
            return (row.BaseRateMinor, row.FreeShippingThresholdMinor, row.PreviewAcceptAnySixDigitPin,
                    row.ServiceablePincodes, row.DeliveryEstimate);
        return (_store.ShippingBaseRateMinor, _store.FreeShippingThresholdMinor, _store.PreviewAcceptAnySixDigitPin,
                _store.ServiceablePincodes, _store.DeliveryEstimate);
    }

    public async Task<QuoteDto> QuoteAsync(string userId, string? pincode, string? country, string? currency, CancellationToken ct = default)
    {
        var cart = await LoadCartForCheckout(userId, ct);

        // Default to India when no country supplied (storefront may quote before an address exists).
        var destCountry = string.IsNullOrWhiteSpace(country) ? "IN" : country!;

        // Currency is decided by the destination (USD international, INR domestic) unless the
        // caller explicitly asked for one. Prices are then resolved in that currency.
        var cur = string.IsNullOrWhiteSpace(currency)
            ? CommerceRules.CurrencyForCountry(destCountry)
            : currency!;

        var subtotal = cart.Sum(c => CommerceRules.UnitPriceMinorFor(cur, c.book.PriceMinor, c.book.PriceMinorUsd) * c.qty);

        var zone = await _zones.ResolveAsync(destCountry, cur, subtotal, ct);

        // For domestic (India) orders the 6-digit pincode serviceability still applies; for
        // international orders the zone's serviceability is what matters.
        bool serviceable;
        if (CommerceRules.IsDomestic(destCountry))
        {
            var (_, _, anyPin, pins, _) = await ShippingAsync(ct);
            serviceable = zone.Serviceable &&
                (string.IsNullOrWhiteSpace(pincode) || CommerceRules.IsServiceablePincode(pincode!, pins, anyPin));
        }
        else
        {
            serviceable = zone.Serviceable;
        }

        return new QuoteDto
        {
            SubtotalMinor = subtotal,
            ShippingMinor = zone.ShippingMinor,
            TotalMinor = subtotal + zone.ShippingMinor,
            Currency = cur,
            PincodeServiceable = serviceable,
            DeliveryEstimate = string.IsNullOrWhiteSpace(zone.DeliveryEstimate) ? _store.DeliveryEstimate : zone.DeliveryEstimate
        };
    }

    public async Task<OrderDto> CheckoutAsync(string userId, string email, CheckoutRequest req, CancellationToken ct = default)
    {
        // Resolve the shipping address (saved or inline).
        var address = await ResolveAddressAsync(userId, req, ct);

        // Resolve shipping by destination country/zone. Checkout charges in the store currency.
        // (For non-India orders the 6-digit pincode rule does not apply.)
        var isDomestic = CommerceRules.IsDomestic(address.Country);
        if (isDomestic)
        {
            var (_, _, anyPin, pins, _) = await ShippingAsync(ct);
            if (!CommerceRules.IsServiceablePincode(address.Pincode, pins, anyPin))
                throw AppException.Validation("We do not currently ship to this pincode.");
        }

        // Everything below runs in a single transaction so stock and order stay consistent.
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var cart = await LoadCartForCheckout(userId, ct, tracking: true);
            if (cart.Count == 0) throw AppException.Validation("Your cart is empty.");

            // The order currency is decided by the shipping destination: USD for international
            // orders, INR for domestic. It is frozen on the order and used for every amount below.
            var orderCurrency = CommerceRules.CurrencyForCountry(address.Country);

            var order = new Order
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
            foreach (var (book, qty) in cart)
            {
                // Re-validate quantity against current stock at the moment of checkout.
                if (!CommerceRules.ValidQuantity(qty, book.Stock, book.TrackInventory))
                    throw AppException.Conflict("OUT_OF_STOCK", $"'{book.Title}' is not available in the requested quantity.");

                var unitMinor = CommerceRules.UnitPriceMinorFor(orderCurrency, book.PriceMinor, book.PriceMinorUsd);
                subtotal += unitMinor * qty;

                order.Items.Add(new OrderItem
                {
                    BookId = book.Id, Title = book.Title, Author = book.Author, Type = book.Type,
                    Slug = book.Slug, Image = book.Image, Language = book.Language,
                    Quantity = qty, PriceMinor = unitMinor, Currency = orderCurrency
                });

                // Reserve stock for tracked inventory.
                if (book.TrackInventory && book.Stock is int stock)
                {
                    book.Stock = stock - qty;
                    _db.InventoryLogs.Add(new InventoryLog
                    {
                        BookId = book.Id, Delta = -qty, Reason = "checkout_reserve",
                        OrderId = order.Id, Actor = userId
                    });
                }
            }

            // Any tracked-inventory line means stock was reserved and must be restored if cancelled.
            order.InventoryReserved = cart.Any(c => c.book.TrackInventory);
            order.SubtotalMinor = subtotal;

            // Zone-based shipping for the destination country, in the order currency.
            var shippingZone = await _zones.ResolveAsync(address.Country, orderCurrency, subtotal, ct);
            if (!shippingZone.Serviceable)
                throw AppException.Validation($"We do not currently ship to {address.Country}.");
            order.ShippingMinor = shippingZone.ShippingMinor;
            order.TotalMinor = order.SubtotalMinor + order.ShippingMinor;
            // Freeze the pre-adjustment total so the admin summary always shows the original value.
            order.OriginalTotalMinor = order.TotalMinor;

            // Attempt payment via the configured provider.
            var payment = await _payments.ChargeAsync(order, ct);
            order.PaymentStatus = payment.Status;
            order.PaymentProvider = payment.Provider;
            order.PaymentReference = payment.Reference;

            // Record the initial payment as an append-only ledger row. For Razorpay it is Pending
            // (confirmed later by webhook); for the test provider it is already Succeeded. This row
            // is never overwritten — adjustments add their own rows.
            order.Payments.Add(new OrderPayment
            {
                OrderId = order.Id,
                Kind = PaymentKind.Initial,
                AmountMinor = order.TotalMinor,
                Currency = order.Currency,
                Status = payment.Status == PaymentStatus.Succeeded
                    ? PaymentRecordStatus.Succeeded
                    : PaymentRecordStatus.Pending,
                Provider = payment.Provider,
                ProviderRef = payment.Reference,
                CapturedAt = payment.Status == PaymentStatus.Succeeded ? DateTime.UtcNow : null
            });

            if (payment.Status == PaymentStatus.Succeeded)
            {
                order.Status = OrderStatus.Confirmed;
                order.StatusHistory.Add(new OrderStatusHistory
                {
                    From = OrderStatus.PaymentPending, To = OrderStatus.Confirmed, Actor = "system"
                });
            }

            _db.Orders.Add(order);

            // Clear the cart.
            await _db.CartItems.Where(c => c.UserId == userId).ExecuteDeleteAsync(ct);

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await _audit.WriteAsync(userId, "order.created", $"orders/{order.Id}",
                new { total = order.TotalMinor, status = order.Status.ToString() }, ct);

            // If payment already succeeded (test provider / sync capture), email the confirmation now.
            // For Razorpay the confirmation is sent from the webhook when capture is verified.
            if (order.PaymentStatus == PaymentStatus.Succeeded)
                await SendPaymentConfirmedAsync(order, ct);

            return ToDto(order);
        });
    }

    public async Task<IReadOnlyList<OrderDto>> ListForUserAsync(string userId, CancellationToken ct = default)
        => await _db.Orders.AsNoTracking().Include(o => o.Items)
            .Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt)
            .Select(o => ToDto(o)).ToListAsync(ct);

    public async Task<OrderDto> GetForUserAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        return ToDto(order);
    }

    public async Task<OrderDto> RequestCancellationAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        if (order.Status is OrderStatus.Shipped or OrderStatus.Delivered or OrderStatus.Cancelled)
            throw AppException.Conflict("NOT_CANCELLABLE", "This order can no longer be cancelled.");
        order.CancellationStatus = RequestStatus.Requested;
        await _db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    public async Task<OrderDto> RequestReturnAsync(string userId, string orderId, CancellationToken ct = default)
    {
        var order = await _db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId, ct)
            ?? throw AppException.NotFound("Order not found.");
        if (order.Status != OrderStatus.Delivered)
            throw AppException.Conflict("NOT_RETURNABLE", "Only delivered orders can be returned.");
        order.ReturnStatus = RequestStatus.Requested;
        await _db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    // ---- helpers ----
    private async Task<List<(Book book, int qty)>> LoadCartForCheckout(string userId, CancellationToken ct, bool tracking = false)
    {
        var query = tracking ? _db.Books.AsQueryable() : _db.Books.AsNoTracking();
        var rows = await _db.CartItems.Where(c => c.UserId == userId)
            .Join(query, c => c.BookId, b => b.Id, (c, b) => new { b, c.Quantity })
            .ToListAsync(ct);
        return rows.Where(r => r.b.Status == ProductStatus.Published)
                   .Select(r => (r.b, r.Quantity)).ToList();
    }

    private async Task<Address> ResolveAddressAsync(string userId, CheckoutRequest req, CancellationToken ct)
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

    /// <summary>Send the payment-confirmed receipt email (best-effort; never throws).</summary>
    private async Task SendPaymentConfirmedAsync(Order order, CancellationToken ct)
    {
        try
        {
            var items = order.Items.Select(i => (i.Title, i.Quantity)).ToList();
            var orderUrl = $"{_adjOpt.PaymentBaseUrl.TrimEnd('/')}/orders/{order.Id}";
            var (subject, html) = EmailTemplates.PaymentConfirmed(
                order.Address.FullName, order.Id, order.TotalMinor, order.Currency,
                items, _store.DeliveryEstimate, orderUrl);
            await _email.SendAsync(order.Email, subject, html, ct);

            // Notify staff of the new paid order (best-effort; never fails checkout).
            var adminEmail = EmailTemplates.Branding.AdminAlertEmail;
            if (!string.IsNullOrWhiteSpace(adminEmail))
            {
                var (aSub, aHtml) = EmailTemplates.AdminNewPaidOrder(
                    order.Id, order.SubtotalMinor, order.ShippingMinor, order.TotalMinor, order.Currency, items);
                await _email.SendAsync(adminEmail, aSub, aHtml, ct);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Payment-confirmed email failed for order {OrderId} (non-fatal).", order.Id);
        }
    }

        internal static OrderDto ToDto(Order o) => new()
    {
        Id = o.Id, Email = o.Email, SubtotalMinor = o.SubtotalMinor, ShippingMinor = o.ShippingMinor,
        TotalMinor = o.TotalMinor, OriginalTotalMinor = o.OriginalTotalMinor == 0 ? o.TotalMinor : o.OriginalTotalMinor,
        Currency = o.Currency, Status = o.Status, PaymentStatus = o.PaymentStatus,
        PaymentProvider = o.PaymentProvider, PaymentReference = o.PaymentReference, TrackingCode = o.TrackingCode,
        CancellationStatus = o.CancellationStatus, ReturnStatus = o.ReturnStatus, CreatedAt = o.CreatedAt,
        Address = new AddressDto
        {
            FullName = o.Address.FullName, Phone = o.Address.Phone, Line1 = o.Address.Line1,
            Line2 = o.Address.Line2, City = o.Address.City, State = o.Address.State,
            Pincode = o.Address.Pincode, Country = o.Address.Country
        },
        Items = o.Items.Select(i => new OrderItemDto
        {
            BookId = i.BookId, Title = i.Title, Author = i.Author, Type = i.Type, Slug = i.Slug,
            Image = i.Image, Language = i.Language, Quantity = i.Quantity, PriceMinor = i.PriceMinor
        }).ToList()
    };
}
