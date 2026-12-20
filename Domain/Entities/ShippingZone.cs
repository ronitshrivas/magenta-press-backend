namespace MagentaPress.Domain.Entities;

/// <summary>
/// A shipping zone: a group of destination countries that share one flat shipping rate.
/// The store ships from India. Countries are matched by ISO-3166 alpha-2 code (e.g. "IN",
/// "US", "RU", "AF"), uppercased. The zone whose IsDefault is true is the catch-all used for
/// any country not explicitly listed in another zone ("rest of world").
/// </summary>
public class ShippingZone
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;   // e.g. "Domestic (India)", "South Asia", "Rest of world"

    // ISO alpha-2 country codes this zone covers (ignored when IsDefault is true).
    public List<string> CountryCodes { get; set; } = new();

    // Flat shipping rate for this zone, in minor units. INR is authoritative; USD optional.
    public int RateMinor { get; set; }
    public int? RateMinorUsd { get; set; }

    // Orders at/above this subtotal (minor units, same currency as the rate) ship free. Null = never free.
    public int? FreeShippingThresholdMinor { get; set; }

    public string DeliveryEstimate { get; set; } = string.Empty; // e.g. "7-14 business days"

    // When false, the store does not ship to this zone; checkout to these countries is blocked.
    public bool IsServiceable { get; set; } = true;

    // Exactly one zone should be the default catch-all for unlisted countries.
    public bool IsDefault { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
