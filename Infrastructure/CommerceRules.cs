using MagentaPress.Domain.Enums;

namespace MagentaPress.Infrastructure;

/// <summary>
/// Pure, server-authoritative commerce rules. These mirror the storefront's commerce.ts
/// so both backends enforce identical pricing, shipping, quantity and order-transition logic.
/// Keeping them pure (no DB access) makes them trivially unit-testable.
/// </summary>
public static class CommerceRules
{
    public const int MaxQuantityPerLine = 10;

    /// <summary>Shipping cost in minor units given a subtotal and the active shipping settings.</summary>
    public static int CalculateShipping(int subtotalMinor, int baseRateMinor, int? freeShippingThresholdMinor)
    {
        if (freeShippingThresholdMinor is not null && subtotalMinor >= freeShippingThresholdMinor) return 0;
        return subtotalMinor > 0 ? baseRateMinor : 0;
    }

    /// <summary>
    /// Normalize a country value (a name or an ISO code) to an uppercase alpha-2 code where
    /// possible. India is recognized from common spellings; otherwise a 2-letter input is
    /// upper-cased and returned, and anything else is returned trimmed/upper so zone matching
    /// can still work if the admin stored full names.
    /// </summary>
    public static string NormalizeCountry(string? country)
    {
        var c = (country ?? "").Trim();
        if (c.Length == 0) return "";
        var upper = c.ToUpperInvariant();
        if (upper is "IN" or "IND" or "INDIA" or "BHARAT") return "IN";
        return upper;
    }

    /// <summary>True when a country counts as domestic (India).</summary>
    public static bool IsDomestic(string? country) => NormalizeCountry(country) == "IN";

    /// <summary>
    /// The checkout currency for a destination country: USD for international orders, INR for
    /// domestic (India). This is the single rule that decides which currency an order is placed in.
    /// </summary>
    public static string CurrencyForCountry(string? country) => IsDomestic(country) ? "INR" : "USD";

    /// <summary>
    /// Resolve a book's unit price, in minor units, for the requested order currency. For USD it
    /// uses the book's USD price when set, and otherwise falls back to the INR minor price so a
    /// book without an explicit USD price is still purchasable internationally. (Admins should set
    /// real USD prices; the fallback only prevents a hard failure.)
    /// </summary>
    public static int UnitPriceMinorFor(string currency, int priceMinorInr, int? priceMinorUsd)
    {
        if (string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase))
            return priceMinorUsd ?? priceMinorInr;
        return priceMinorInr;
    }

    /// <summary>A quantity is valid when it is a whole number in [1, 10] and, if inventory is
    /// tracked, does not exceed available stock.</summary>
    public static bool ValidQuantity(int quantity, int? stock, bool trackInventory)
    {
        if (quantity < 1 || quantity > MaxQuantityPerLine) return false;
        if (!trackInventory) return true;
        return stock is not null && quantity <= stock;
    }

    // Allowed order-status transitions, matching the storefront state machine.
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Transitions = new()
    {
        [OrderStatus.PaymentPending]            = new[] { OrderStatus.Confirmed, OrderStatus.Cancelled },
        [OrderStatus.Confirmed]                 = new[] { OrderStatus.Processing, OrderStatus.Cancelled },
        // From Processing an order either waits on an adjustment payment, goes straight to
        // ready-for-dispatch (no adjustment, or adjustment already settled), or is cancelled.
        [OrderStatus.Processing]                = new[] { OrderStatus.AwaitingAdjustmentPayment, OrderStatus.ReadyForDispatch, OrderStatus.Shipped, OrderStatus.Cancelled },
        // Once the outstanding balance is settled the order becomes ready for dispatch.
        [OrderStatus.AwaitingAdjustmentPayment] = new[] { OrderStatus.ReadyForDispatch, OrderStatus.Cancelled },
        [OrderStatus.ReadyForDispatch]          = new[] { OrderStatus.Shipped, OrderStatus.Cancelled },
        [OrderStatus.Shipped]                   = new[] { OrderStatus.Delivered },
        [OrderStatus.Delivered]                 = Array.Empty<OrderStatus>(),
        [OrderStatus.Cancelled]                 = Array.Empty<OrderStatus>()
    };

    public static bool CanTransitionOrder(OrderStatus from, OrderStatus to)
        => from == to || (Transitions.TryGetValue(from, out var next) && next.Contains(to));

    /// <summary>Whether a 6-digit pincode is serviceable under the given settings.</summary>
    public static bool IsServiceablePincode(string pincode, IReadOnlyCollection<string> serviceable, bool acceptAnySixDigit)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(pincode, "^\\d{6}$")) return false;
        if (serviceable.Count > 0) return serviceable.Contains(pincode);
        return acceptAnySixDigit;
    }
}
