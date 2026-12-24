using System.Net;

namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// Builds branded HTML emails with a consistent Magenta Press shell. Each method returns a
/// (subject, htmlBody) pair ready for <see cref="IEmailSender.SendAsync"/>. All dynamic text is
/// HTML-encoded to avoid injection into the markup.
/// </summary>
public static class EmailTemplates
{
    private const string Brand = "#7a1f3d";       // Magenta Press maroon
    private const string BrandDark = "#5e162f";
    private const string Ink = "#1f2937";
    private const string Muted = "#6b7280";

    /// <summary>Wrap body HTML in the shared responsive shell (logo wordmark + footer).</summary>
    private static string Shell(string innerHtml) => $@"
<!DOCTYPE html>
<html>
<head><meta charset=""utf-8""><meta name=""viewport"" content=""width=device-width, initial-scale=1.0""></head>
<body style=""margin:0;padding:0;background:#f4f1f2;font-family:-apple-system,Segoe UI,Roboto,Helvetica,Arial,sans-serif;color:{Ink};"">
  <table role=""presentation"" width=""100%"" cellpadding=""0"" cellspacing=""0"" style=""background:#f4f1f2;padding:24px 0;"">
    <tr><td align=""center"">
      <table role=""presentation"" width=""560"" cellpadding=""0"" cellspacing=""0"" style=""max-width:560px;width:100%;background:#ffffff;border-radius:12px;overflow:hidden;box-shadow:0 1px 3px rgba(0,0,0,0.08);"">
        <tr><td style=""background:{Brand};padding:22px 32px;"">
          <span style=""color:#ffffff;font-size:20px;font-weight:700;letter-spacing:0.5px;"">MAGENTA PRESS</span>
          <div style=""color:#f0d9e1;font-size:11px;letter-spacing:1.5px;margin-top:2px;"">BOOKS ON THE SPIRITUAL LIFE</div>
        </td></tr>
        <tr><td style=""padding:32px;font-size:15px;line-height:1.6;"">{innerHtml}</td></tr>
        <tr><td style=""padding:20px 32px;background:#faf7f8;border-top:1px solid #eee;color:{Muted};font-size:12px;line-height:1.5;"">
          You are receiving this email from Magenta Press.<br>
          If you did not expect it, you can safely ignore this message.
        </td></tr>
      </table>
    </td></tr>
  </table>
</body>
</html>";

    private static string Button(string href, string label) => $@"
<table role=""presentation"" cellpadding=""0"" cellspacing=""0"" style=""margin:24px 0;"">
  <tr><td style=""border-radius:8px;background:{Brand};"">
    <a href=""{href}"" style=""display:inline-block;padding:13px 28px;color:#ffffff;text-decoration:none;font-weight:600;font-size:15px;border-radius:8px;"">{label}</a>
  </td></tr>
</table>";

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    /// <summary>Welcome email sent after a customer registers.</summary>
    public static (string subject, string html) Welcome(string displayName)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var body = $@"
<h1 style=""margin:0 0 16px;font-size:22px;color:{BrandDark};"">Welcome to Magenta Press</h1>
<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">Thank you for creating an account with Magenta Press. You can now browse our
catalogue of books on the spiritual life, track your orders, and check out faster.</p>
<p style=""margin:0 0 14px;"">We're glad to have you with us.</p>
<p style=""margin:18px 0 0;color:{Muted};"">— The Magenta Press Team</p>";
        return ("Welcome to Magenta Press", Shell(body));
    }

    /// <summary>Password-reset email with a secure, time-limited link.</summary>
    public static (string subject, string html) PasswordReset(string displayName, string resetUrl, int expiryMinutes)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var body = $@"
<h1 style=""margin:0 0 16px;font-size:22px;color:{BrandDark};"">Reset your password</h1>
<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">We received a request to reset the password for your Magenta Press account.
Click the button below to choose a new password. This link expires in {expiryMinutes} minutes
and can be used only once.</p>
{Button(E(resetUrl), "Reset password")}
<p style=""margin:0 0 8px;color:{Muted};font-size:13px;"">If the button does not work, copy and paste this link into your browser:</p>
<p style=""margin:0 0 14px;word-break:break-all;font-size:13px;""><a href=""{E(resetUrl)}"" style=""color:{Brand};"">{E(resetUrl)}</a></p>
<p style=""margin:14px 0 0;"">If you did not request a password reset, no action is needed — your password stays unchanged.</p>";
        return ("Reset your Magenta Press password", Shell(body));
    }

    /// <summary>One-time passcode (OTP) email.</summary>
    public static (string subject, string html) Otp(string displayName, string code, int expiryMinutes, string purpose)
    {
        var name = string.IsNullOrWhiteSpace(displayName) ? "Reader" : E(displayName);
        var intro = purpose switch
        {
            "login" => "Use the code below to sign in to your Magenta Press account.",
            "email_verification" => "Use the code below to verify your email address.",
            _ => "Use the code below to continue."
        };
        var body = $@"
<h1 style=""margin:0 0 16px;font-size:22px;color:{BrandDark};"">Your verification code</h1>
<p style=""margin:0 0 14px;"">Dear {name},</p>
<p style=""margin:0 0 14px;"">{intro}</p>
<div style=""margin:24px 0;text-align:center;"">
  <span style=""display:inline-block;font-size:34px;font-weight:700;letter-spacing:10px;color:{BrandDark};
    background:#faf1f4;border:1px solid #f0d9e1;border-radius:10px;padding:16px 24px;"">{E(code)}</span>
</div>
<p style=""margin:0 0 14px;color:{Muted};"">This code expires in {expiryMinutes} minutes. Do not share it with anyone.</p>
<p style=""margin:14px 0 0;"">If you did not request this code, you can safely ignore this email.</p>";
        return ("Your Magenta Press verification code", Shell(body));
    }
}
