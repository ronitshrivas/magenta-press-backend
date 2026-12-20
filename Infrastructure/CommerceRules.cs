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
        [OrderStatus.PaymentPending] = new[] { OrderStatus.Confirmed, OrderStatus.Cancelled },
        [OrderStatus.Confirmed]      = new[] { OrderStatus.Processing, OrderStatus.Cancelled },
        [OrderStatus.Processing]     = new[] { OrderStatus.Shipped, OrderStatus.Cancelled },
        [OrderStatus.Shipped]        = new[] { OrderStatus.Delivered },
        [OrderStatus.Delivered]      = Array.Empty<OrderStatus>(),
        [OrderStatus.Cancelled]      = Array.Empty<OrderStatus>()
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
