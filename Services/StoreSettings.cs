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


/// <summary>Options for auth-related emails and tokens (password reset, OTP, welcome).
/// Bound from the "Auth" config section (env vars Auth__*).</summary>
public class AuthEmailOptions
{
    public const string SectionName = "Auth";

    /// <summary>Storefront base URL used to build the password-reset link. No trailing slash.</summary>
    public string FrontendBaseUrl { get; set; } = "http://localhost:3000";

    /// <summary>Path on the storefront that handles the reset token (token appended as ?token=).</summary>
    public string ResetPasswordPath { get; set; } = "/reset-password";

    public int ResetTokenExpiryMinutes { get; set; } = 15;

    public int OtpExpiryMinutes { get; set; } = 10;
    public int OtpMaxAttempts { get; set; } = 5;
    public int OtpResendCooldownSeconds { get; set; } = 60;

    /// <summary>Send a welcome email when a customer registers.</summary>
    public bool SendWelcomeEmail { get; set; } = true;
}


/// <summary>Google Sign-In settings (env vars Google__*). ClientIds is the set of accepted OAuth
/// client IDs (web/android/ios); a Google ID token is accepted only if its audience is one of these.</summary>
public class GoogleAuthOptions
{
    public const string SectionName = "Google";
    public List<string> ClientIds { get; set; } = new();
    /// <summary>Require Google to have verified the email before accepting it.</summary>
    public bool RequireVerifiedEmail { get; set; } = true;
}
