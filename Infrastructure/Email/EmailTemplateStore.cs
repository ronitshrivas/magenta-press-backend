using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// Loads the Magenta email-kit HTML templates from disk (published next to the app under
/// Infrastructure/Email/Templates), caches them, and renders them with per-email data merged over
/// the shared branding values. Returns the final HTML ready for <see cref="IEmailSender"/>.
/// </summary>
public interface IEmailTemplateStore
{
    /// <summary>Render the named template (e.g. "01-Verification-OTP") with the given fields.
    /// Shared branding placeholders (ASSET_BASE, SUPPORT_EMAIL, HOME_URL, BRAND) are supplied
    /// automatically; <paramref name="vars"/> overrides/extends them, and <paramref name="items"/>
    /// fills any {% for item in ITEMS %} loop.</summary>
    string Render(string templateName, IDictionary<string, string> vars,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? items = null);
}

public class EmailTemplateStore : IEmailTemplateStore
{
    private readonly EmailBrandingOptions _brand;
    private readonly ILogger<EmailTemplateStore> _log;
    private readonly string _templateDir;
    private readonly ConcurrentDictionary<string, string> _cache = new();

    public EmailTemplateStore(IOptions<EmailBrandingOptions> brand, IHostEnvironment env, ILogger<EmailTemplateStore> log)
    {
        _brand = brand.Value;
        _log = log;
        _templateDir = Path.Combine(env.ContentRootPath, "Infrastructure", "Email", "Templates");
    }

    public string Render(string templateName, IDictionary<string, string> vars,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? items = null)
    {
        var template = Load(templateName);
        if (template is null)
        {
            _log.LogError("Email template '{Name}' not found in {Dir}", templateName, _templateDir);
            // Fall back to a minimal message so sending never hard-fails on a missing file.
            return $"<p>{(vars.TryGetValue("FALLBACK_TEXT", out var f) ? f : "Magenta Press")}</p>";
        }

        // Merge shared branding placeholders; per-email vars win.
        var merged = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ASSET_BASE"] = _brand.AssetBase.TrimEnd('/'),
            ["BRAND"] = _brand.Brand,
            ["SUPPORT_EMAIL"] = _brand.SupportEmail,
            ["HOME_URL"] = _brand.HomeUrl,
            ["BUSINESS_ADDRESS"] = "Magenta Press & Publication",
        };
        foreach (var kv in vars) merged[kv.Key] = kv.Value;

        return EmailRenderer.Render(template, merged, items);
    }

    private string? Load(string name)
    {
        return _cache.GetOrAdd(name, n =>
        {
            var path = Path.Combine(_templateDir, n + ".html");
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }) is { Length: > 0 } html ? html : null;
    }
}
