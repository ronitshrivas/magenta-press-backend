using System.Net;

namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// Builds branded HTML emails with a consistent Magenta Press shell. Each method returns a
/// (subject, htmlBody) pair ready for <see cref="IEmailSender.SendAsync"/>. All dynamic text is
/// HTML-encoded to avoid injection into the markup. The design is text/CSS only (no external
/// images) so it renders reliably in every mail client without broken-image placeholders.
/// </summary>
public static class EmailTemplates
{
    private const string Brand = "#7a1f3d";       // Magenta Press maroon
    private const string BrandDark = "#5e162f";
    private const string Accent = "#b23a67";      // lighter magenta
    private const string Ink = "#2b2330";
    private const string Muted = "#8a8190";
    private const string Paper = "#faf7f8";
    private const string Line = "#efe7ec";
    private const string SiteLabel = "www.mybaato.com";

    /// <summary>Public base URL for email images (logo, portrait, book covers). Set once at startup
    /// from EmailOptions.AssetBaseUrl. When empty, image sections are omitted and the emails render
    /// as a clean text-only design. Example: https://api.mybaato.com/uploads/email</summary>
    public static string AssetBaseUrl { get; set; } = "";

    private static bool HasAssets => !string.IsNullOrWhiteSpace(AssetBaseUrl);
    private static string Asset(string file) => $"{AssetBaseUrl.TrimEnd('/')}/{file}";

    /// <summary>Optional portrait band ("Every story has a beginning"), shown only when assets exist.</summary>
    private static string PortraitBand() => !HasAssets ? "" : $@"
<tr><td style=""padding:0 36px 8px;"">
  <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0""><tr>
    <td style=""vertical-align:middle;width:58%;"">
      <div style=""color:{Accent};font-size:11px;letter-spacing:2px;margin-bottom:8px;"">A PAGE BEYOND THE CODE</div>
      <div style=""font-size:22px;color:{BrandDark};font-weight:700;line-height:1.2;"">Every story has<br>a <em style=""color:{Accent};"">beginning.</em></div>
      <div style=""font-size:13px;color:{Muted};margin-top:10px;line-height:1.5;"">Thank you for being part of Magenta Press. A world of ideas and reflection awaits.</div>
    </td>
    <td style=""vertical-align:middle;width:42%;text-align:right;"">
      <img src=""{Asset("sri-m.jpg")}"" alt="""" width=""150"" style=""width:150px;max-width:100%;border-radius:12px;"">
    </td>
  </tr></table>
</td></tr>";

    /// <summary>Optional book-covers row ("Stories of Discovery"), shown only when assets exist.</summary>
    private static string BooksBand() => !HasAssets ? "" : $@"
<tr><td style=""padding:8px 36px 28px;text-align:center;"">
  <div style=""color:{Accent};font-size:11px;letter-spacing:2px;margin-bottom:6px;"">STORIES OF DISCOVERY</div>
  <div style=""font-size:18px;color:{BrandDark};font-weight:700;margin-bottom:16px;"">Explore the world within.</div>
  <table role=""presentation"" cellpadding=""0"" cellspacing=""0"" style=""margin:0 auto;""><tr>
    <td style=""padding:0 5px;""><img src=""{Asset("book-1.jpg")}"" alt="""" width=""84"" style=""width:84px;border-radius:6px;""></td>
    <td style=""padding:0 5px;""><img src=""{Asset("book-2.jpg")}"" alt="""" width=""84"" style=""width:84px;border-radius:6px;""></td>
    <td style=""padding:0 5px;""><img src=""{Asset("book-3.jpg")}"" alt="""" width=""84"" style=""width:84px;border-radius:6px;""></td>
    <td style=""padding:0 5px;""><img src=""{Asset("book-4.jpg")}"" alt="""" width=""84"" style=""width:84px;border-radius:6px;""></td>
  </tr></table>
</td></tr>";


    // ---------------------------------------------------------------------
    // Shared shell: header wordmark, content slot, a reflective quote band,
    // and a maroon footer. innerHtml is the per-email content.
    // ---------------------------------------------------------------------
    private static string Shell(string innerHtml, bool withQuote = true, bool withImages = false) => $@"
<!DOCTYPE html>
<html>
<head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width, initial-scale=1.0""></head>
<body style=""margin:0;padding:0;background:#f1ecef;font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:{Ink};"">
  <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#f1ecef;padding:24px 0;"">
    <tr><td align=""center"">
      <table role=""presentation"" width=""600"" cellpadding=""0"" cellspacing=""0"" style=""max-width:600px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;box-shadow:0 2px 10px rgba(90,22,47,0.08);"">

        <!-- Header -->
        <tr><td style=""padding:26px 36px 18px;border-bottom:1px solid {Line};"">
          <table role=""presentation"" cellpadding=""0"" cellspacing=""0""><tr>
            <td style=""vertical-align:middle;"">
              <span style=""display:inline-block;width:34px;height:34px;line-height:34px;text-align:center;
                background:{Brand};color:#ffffff;border-radius:8px;font-size:20px;font-weight:700;"">m</span>
            </td>
            <td style=""vertical-align:middle;padding-left:12px;"">
              <span style=""font-size:19px;font-weight:700;color:{BrandDark};"">Magenta Press</span>
              <span style=""font-size:11px;letter-spacing:1.5px;color:{Muted};display:block;margin-top:1px;"">&amp; PUBLICATION</span>
            </td>
          </tr></table>
        </td></tr>

        <!-- Content -->
        <tr><td style=""padding:32px 36px;font-size:15px;line-height:1.6;"">{innerHtml}</td></tr>

        {(withImages ? PortraitBand() : "")}
        {(withImages ? BooksBand() : "")}
        {(withQuote ? QuoteBand() : "")}

        <!-- Footer -->
        <tr><td style=""padding:26px 36px;background:{Brand};text-align:center;"">
          <div style=""color:#ffffff;font-size:17px;font-weight:600;"">Magenta Press &amp; Publication</div>
          <div style=""color:#e7c6d3;font-size:11px;letter-spacing:2px;margin-top:6px;"">BOOKS &middot; DIALOGUES &middot; INSIGHTS</div>
          <div style=""margin-top:14px;""><a href=""https://{SiteLabel}"" style=""color:#f0d9e1;font-size:13px;text-decoration:underline;"">{SiteLabel}</a></div>
        </td></tr>

      </table>
      <div style=""max-width:600px;margin:14px auto 0;color:{Muted};font-size:11px;text-align:center;line-height:1.5;"">
        You are receiving this email from Magenta Press.<br>If you did not expect it, you can safely ignore this message.
      </div>
    </td></tr>
  </table>
</body>
</html>";

    private static string QuoteBand() => $@"
<tr><td style=""padding:0 36px 32px;"">
  <div style=""border-top:1px solid {Line};padding-top:26px;text-align:center;"">
    <div style=""color:{Accent};font-size:11px;letter-spacing:2px;margin-bottom:14px;"">WORDS TO CARRY WITH YOU</div>
    <div style=""font-size:16px;font-style:italic;color:{Ink};line-height:1.5;max-width:420px;margin:0 auto;"">
      &ldquo;Watch inner unrest without feeding it; it fades on its own.&rdquo;
    </div>
    <div style=""color:{Muted};font-size:12px;letter-spacing:1px;margin-top:10px;"">&mdash; SRI M</div>
  </div>
</td></tr>";

    private static string Button(string href, string label) => $@"
<table role=""presentation"" cellpadding=""0"" cellspacing=""0"" style=""margin:24px auto;""><tr>
  <td style=""border-radius:10px;background:{Brand};"">
    <a href=""{href}"" style=""display:inline-block;padding:14px 32px;color:#ffffff;text-decoration:none;font-weight:600;font-size:15px;border-radius:10px;"">{label}</a>
  </td>
</tr></table>";

    private static string Eyebrow(string text) =>
        $@"<div style=""color:{Accent};font-size:11px;letter-spacing:2px;margin-bottom:8px;text-align:center;"">{text}</div>";

    private static string H1(string text) =>
        $@"<h1 style=""margin:0 0 18px;font-size:23px;color:{BrandDark};text-align:center;font-weight:700;"">{text}</h1>";

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    // Money helper: minor units -> display string with currency symbol.
    private static string Money(int minor, string currency)
    {
        var major = minor / 100m;
        var sym = currency.ToUpperInvariant() switch { "USD" => "$", "INR" => "\u20b9", _ => "" };
        return $"{sym}{major:0.00} {currency.ToUpperInvariant()}";
    }

    // A simple label/value detail row used inside a bordered card.
    private static string Row(string label, string value) => $@"
<tr>
  <td style=""padding:9px 0;color:{Muted};font-size:13px;"">{E(label)}</td>
  <td style=""padding:9px 0;color:{Ink};font-size:14px;font-weight:600;text-align:right;"">{value}</td>
</tr>";

    private static string Card(string innerRows) => $@"
<table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0""
  style=""background:{Paper};border:1px solid {Line};border-radius:12px;padding:6px 18px;margin:8px 0 4px;"">
  {innerRows}
</table>";

    // =====================================================================
    // Existing emails (kept): Welcome, PasswordReset, Otp
    // =====================================================================

    public static (string subject, string html) Welcome(string displayName)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var body =
            Eyebrow("A PAGE BEYOND THE CODE") +
            H1("Welcome to Magenta Press") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">Thank you for being part of Magenta Press. A world of ideas and reflection awaits &mdash;
browse our catalogue of books on the spiritual life, track your orders, and check out faster.</p>
{Button("https://" + SiteLabel, "Explore the catalogue")}
<p style=""margin:14px 0 0;color:{Muted};text-align:center;"">We're glad to have you with us.</p>";
        return ("Welcome to Magenta Press", Shell(body));
    }

    public static (string subject, string html) PasswordReset(string displayName, string resetUrl, int expiryMinutes)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var body =
            Eyebrow("SECURE ACCOUNT ACTION") +
            H1("Reset your password") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">We received a request to reset the password for your Magenta Press account.
Choose a new password using the button below. This link expires in {expiryMinutes} minutes and can be used once.</p>
{Button(E(resetUrl), "Reset password")}
<p style=""margin:0 0 8px;color:{Muted};font-size:13px;text-align:center;"">If the button does not work, copy this link:</p>
<p style=""margin:0 0 14px;word-break:break-all;font-size:12px;text-align:center;""><a href=""{E(resetUrl)}"" style=""color:{Brand};"">{E(resetUrl)}</a></p>
<p style=""margin:14px 0 0;color:{Muted};text-align:center;"">If you did not request this, your password stays unchanged.</p>";
        return ("Reset your Magenta Press password", Shell(body));
    }

    public static (string subject, string html) Otp(string displayName, string code, int expiryMinutes, string purpose)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var intro = purpose switch
        {
            "login" => "Use the code below to sign in to your Magenta Press account.",
            "email_verification" => "Use the code below to verify your email address.",
            _ => "Use the code below to continue."
        };
        var body =
            Eyebrow("SECURE EMAIL VERIFICATION") +
            H1("Your verification code") +
            $@"<p style=""margin:0 0 6px;text-align:center;color:{Muted};"">{intro}</p>
<div style=""margin:22px 0;text-align:center;"">
  <span style=""display:inline-block;font-size:38px;font-weight:700;letter-spacing:12px;color:{BrandDark};
    background:#ffffff;border:2px solid {Line};border-radius:12px;padding:18px 28px;"">{E(code)}</span>
</div>
<p style=""margin:0;text-align:center;color:{Muted};font-size:13px;"">&#9201; Expires in <strong style=""color:{Ink};"">{expiryMinutes} minutes</strong></p>
<p style=""margin:6px 0 0;text-align:center;color:{Muted};font-size:12px;"">Only enter this code on Magenta Press. Never share it with anyone.</p>";
        return ("Your Magenta Press verification code", Shell(body, withImages: true));
    }

    // =====================================================================
    // New emails
    // =====================================================================

    /// <summary>Order payment-confirmed receipt.</summary>
    public static (string subject, string html) PaymentConfirmed(
        string displayName, string orderId, int totalMinor, string currency,
        IReadOnlyList<(string title, int qty)> items, string? deliveryEstimate, string orderUrl)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var itemLines = string.Join("", items.Select(i =>
            $@"<tr><td style=""padding:6px 0;color:{Ink};font-size:14px;"">{E(i.title)}</td>
               <td style=""padding:6px 0;color:{Muted};font-size:14px;text-align:right;"">&times; {i.qty}</td></tr>"));
        var card = Card(
            itemLines +
            $@"<tr><td colspan=""2"" style=""border-top:1px solid {Line};padding-top:4px;""></td></tr>" +
            Row("Order", "#" + E(orderId)) +
            Row("Total paid", Money(totalMinor, currency)) +
            (string.IsNullOrWhiteSpace(deliveryEstimate) ? "" : Row("Delivery", E(deliveryEstimate))));
        var body =
            Eyebrow("PAYMENT CONFIRMED") +
            H1("Thank you for your order") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">Your payment has been received and your order is confirmed. Here are the details:</p>
{card}
{Button(E(orderUrl), "View your order")}
<p style=""margin:8px 0 0;text-align:center;color:{Muted};"">We'll email you again when your order is dispatched.</p>";
        return ($"Order confirmed \u2014 #{orderId}", Shell(body));
    }

    /// <summary>Shipping-adjustment payment request (international shipping top-up).</summary>
    public static (string subject, string html) PaymentAdjustment(
        string displayName, string orderId, int amountMinor, string currency, string reason, string payUrl)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var card = Card(
            Row("Order", "#" + E(orderId)) +
            Row("Reason", E(reason)) +
            Row("Amount due", Money(amountMinor, currency)));
        var body =
            Eyebrow("ACTION NEEDED") +
            H1("Shipping adjustment") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">After verifying the actual shipping cost for your order, a small additional amount is
required before we can dispatch it.</p>
{card}
{Button(E(payUrl), "Pay outstanding balance")}
<p style=""margin:8px 0 0;text-align:center;color:{Muted};"">Your order ships as soon as this payment is received.</p>";
        return ($"Action needed: shipping adjustment \u2014 #{orderId}", Shell(body));
    }

    /// <summary>Order dispatched / shipping email with tracking.</summary>
    public static (string subject, string html) OrderShipped(
        string displayName, string orderId, string courier, string trackingNumber, string trackingUrl)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var card = Card(
            Row("Order", "#" + E(orderId)) +
            Row("Courier", E(courier)) +
            Row("Tracking number", E(trackingNumber)));
        var body =
            Eyebrow("ON ITS WAY") +
            H1("Your order has been dispatched") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">Good news &mdash; your Magenta Press order is on its way to you.</p>
{card}
{(string.IsNullOrWhiteSpace(trackingUrl) ? "" : Button(E(trackingUrl), "Track your shipment"))}
<p style=""margin:8px 0 0;text-align:center;color:{Muted};"">Thank you for shopping with Magenta Press.</p>";
        return ($"Your order has shipped \u2014 #{orderId}", Shell(body));
    }

    /// <summary>Shipping status / location update email.</summary>
    public static (string subject, string html) ShippingUpdate(
        string displayName, string orderId, string status, string? location, string trackingUrl)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var card = Card(
            Row("Order", "#" + E(orderId)) +
            Row("Status", E(status)) +
            (string.IsNullOrWhiteSpace(location) ? "" : Row("Location", E(location))));
        var body =
            Eyebrow("SHIPPING UPDATE") +
            H1("An update on your delivery") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">Here is the latest status of your Magenta Press order:</p>
{card}
{(string.IsNullOrWhiteSpace(trackingUrl) ? "" : Button(E(trackingUrl), "Track your shipment"))}";
        return ($"Shipping update \u2014 #{orderId}", Shell(body));
    }

    /// <summary>New book / release announcement.</summary>
    public static (string subject, string html) NewBook(
        string displayName, string title, string author, string? blurb, string bookUrl)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var body =
            Eyebrow("STORIES OF DISCOVERY") +
            H1("A new title has arrived") +
            $@"<p style=""margin:0 0 14px;"">Dear {name},</p>
<div style=""text-align:center;margin:18px 0;"">
  <div style=""font-size:20px;font-weight:700;color:{BrandDark};"">{E(title)}</div>
  <div style=""font-size:14px;color:{Muted};margin-top:4px;"">by {E(author)}</div>
</div>
{(string.IsNullOrWhiteSpace(blurb) ? "" : $@"<p style=""margin:0 0 14px;text-align:center;"">{E(blurb)}</p>")}
{Button(E(bookUrl), "Explore the world within")}";
        return ($"New from Magenta Press: {title}", Shell(body));
    }

    /// <summary>Newsletter wrapper around admin-authored HTML/text content.</summary>
    public static (string subject, string html) Newsletter(string subject, string contentHtml, string? unsubscribeUrl)
    {
        var body =
            Eyebrow("MAGENTA PRESS NEWSLETTER") +
            H1(E(subject)) +
            $@"<div style=""font-size:15px;line-height:1.7;"">{contentHtml}</div>" +
            (string.IsNullOrWhiteSpace(unsubscribeUrl) ? "" :
                $@"<p style=""margin:22px 0 0;text-align:center;color:{Muted};font-size:12px;"">
                   <a href=""{E(unsubscribeUrl)}"" style=""color:{Muted};"">Unsubscribe</a></p>");
        return (subject, Shell(body));
    }
}
