namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// Shared values injected into every email template from the kit (links, support address, image
/// host). Bound from the "EmailBranding" config section (env vars EmailBranding__*). These fill the
/// template placeholders that are the same across all emails.
/// </summary>
public class EmailBrandingOptions
{
    public const string SectionName = "EmailBranding";

    /// <summary>Absolute HTTPS directory holding the email images, no trailing slash.
    /// e.g. https://api.mybaato.com/uploads/email</summary>
    public string AssetBase { get; set; } = "";

    public string Brand { get; set; } = "Magenta Press";
    public string SupportEmail { get; set; } = "support@mybaato.com";

    /// <summary>Public storefront base URL (no trailing slash), e.g. https://www.mybaato.com</summary>
    public string SiteBaseUrl { get; set; } = "https://www.mybaato.com";

    /// <summary>Admin panel base URL for staff links in admin alert emails.</summary>
    public string AdminBaseUrl { get; set; } = "https://www.mybaato.com/admin";

    /// <summary>Recipient for internal admin alert emails (new paid order, low stock, quote needed).</summary>
    public string AdminAlertEmail { get; set; } = "";

    public string HomeUrl => SiteBaseUrl.TrimEnd('/');
    public string OrderUrl(string orderId) => $"{SiteBaseUrl.TrimEnd('/')}/orders/{orderId}";
    public string AdminOrderUrl(string orderId) => $"{AdminBaseUrl.TrimEnd('/')}/orders/{orderId}";
}
