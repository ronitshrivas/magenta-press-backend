namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// SMTP + sender settings, bound from the "Email" config section (env vars Email__*).
/// Leave Host blank to disable sending entirely (the sender becomes a no-op that logs).
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    public string Host { get; set; } = string.Empty;   // e.g. smtp.gmail.com / smtp-relay.brevo.com
    public int Port { get; set; } = 587;
    public bool UseStartTls { get; set; } = true;       // true for 587, false for 465-implicit (rare)
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = "no-reply@magentapress.in";
    public string FromName { get; set; } = "Magenta Press";

    // Base URL used to build links in emails (e.g. the unsubscribe link). No trailing slash.
    public string SiteBaseUrl { get; set; } = "https://www.magentapress.in";

    // Public base URL where email image assets (logo, Sri M portrait, book covers) are served.
    // The backend serves its uploads folder at /uploads, so point this at the email subfolder,
    // e.g. https://api.mybaato.com/uploads/email . Leave blank to render emails without images.
    public string AssetBaseUrl { get; set; } = "";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}
