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

    /// <summary>"disabled" | "test" | "razorpay".</summary>
    public string Provider { get; set; } = "disabled";

    /// <summary>Razorpay publishable key id (safe to expose to the browser checkout).</summary>
    public string? RazorpayKeyId { get; set; }

    /// <summary>Razorpay API secret (server-only; used for the create-order Basic auth).</summary>
    public string? RazorpayKeySecret { get; set; }

    /// <summary>Razorpay webhook secret used to verify the HMAC signature of inbound events.</summary>
    public string? RazorpayWebhookSecret { get; set; }

    /// <summary>Razorpay REST API base URL (override only for testing).</summary>
    public string RazorpayApiBase { get; set; } = "https://api.razorpay.com/v1";
}

public class DownloadOptions
{
    public const string SectionName = "Downloads";
    public int TicketLifetimeSeconds { get; set; } = 60;
}
