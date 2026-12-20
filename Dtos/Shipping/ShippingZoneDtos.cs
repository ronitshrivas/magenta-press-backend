using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Shipping;

/// <summary>Admin create/update payload for a shipping zone.</summary>
public class ShippingZoneRequest
{
    public int Id { get; set; } // 0 => create
    [Required, MaxLength(120)] public string Name { get; set; } = string.Empty;
    public List<string> CountryCodes { get; set; } = new(); // ISO alpha-2, e.g. ["US","GB"]
    public int RateMinor { get; set; }
    public int? RateMinorUsd { get; set; }
    public int? FreeShippingThresholdMinor { get; set; }
    [MaxLength(200)] public string DeliveryEstimate { get; set; } = string.Empty;
    public bool IsServiceable { get; set; } = true;
    public bool IsDefault { get; set; }
}
