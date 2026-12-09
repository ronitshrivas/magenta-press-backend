namespace MagentaPress.Services;

/// <summary>Bound from the "Store" and "Payments"/"Downloads" config sections; defaults used
/// when no row exists in the ShippingSettings table yet.</summary>
public class StoreSettingsOptions
{
    public const string SectionName = "Store";
    public string Currency { get; set; } = "INR";
    public int ShippingBaseRateMinor { get; set; } = 5000;
    public int? FreeShippingThresholdMinor { get; set; } = 100000;
    public string DeliveryEstimate { get; set; } = "Dispatched in 2-4 business days.";
    public bool PreviewAcceptAnySixDigitPin { get; set; } = true;
    public List<string> ServiceablePincodes { get; set; } = new();
}

public class PaymentOptions
{
    public const string SectionName = "Payments";
    public string Provider { get; set; } = "disabled"; // "disabled" | "test"
}

public class DownloadOptions
{
    public const string SectionName = "Downloads";
    public int TicketLifetimeSeconds { get; set; } = 60;
}
