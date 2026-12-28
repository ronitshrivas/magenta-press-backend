using System.Net;

namespace MagentaPress.Infrastructure.Email;

/// <summary>
/// Produces (subject, htmlBody) pairs for every transactional/marketing/admin email, rendering the
/// Magenta email-kit HTML templates via <see cref="IEmailTemplateStore"/>. The store is set once at
/// startup so these methods stay static and existing call sites are unchanged. All dynamic values
/// are HTML-escaped by the renderer; keys ending in _HTML are treated as pre-sanitized markup.
/// </summary>
public static class EmailTemplates
{
    /// <summary>Set once at app startup from DI so the static facade can render kit templates.</summary>
    public static IEmailTemplateStore? Store { get; set; }
    public static EmailBrandingOptions Branding { get; set; } = new();

    private static string R(string template, Dictionary<string, string> vars,
        IReadOnlyList<IReadOnlyDictionary<string, string>>? items = null)
        => Store is not null
            ? Store.Render(template, vars, items)
            : $"<p>{WebUtility.HtmlEncode(vars.TryGetValue("FALLBACK_TEXT", out var f) ? f : "Magenta Press")}</p>";

    private static string First(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return "Reader";
        var sp = displayName.Trim().IndexOf(' ');
        return sp > 0 ? displayName.Trim()[..sp] : displayName.Trim();
    }

    private static string Money(int minor, string currency)
    {
        var major = minor / 100m;
        var sym = currency.ToUpperInvariant() switch { "USD" => "$", "INR" => "\u20b9", _ => "" };
        return $"{sym}{major:0.00}";
    }

    // =====================================================================
    // Account emails
    // =====================================================================

    public static (string subject, string html) Otp(string displayName, string code, int expiryMinutes, string purpose)
    {
        // Purpose decides which template: password reset uses 07, everything else 01.
        var template = purpose == "password_reset" ? "07-Password-Reset-OTP" : "01-Verification-OTP";
        var subject = purpose == "password_reset"
            ? "Your Magenta password reset code"
            : "Your Magenta verification code";
        var html = R(template, new()
        {
            ["OTP_CODE"] = code,
            ["EXPIRY_MINUTES"] = expiryMinutes.ToString(),
        });
        return (subject, html);
    }

    public static (string subject, string html) Welcome(string displayName)
    {
        var first = First(displayName);
        var html = R("06-Welcome", new()
        {
            ["FIRST_NAME"] = first,
            ["ACCOUNT_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/account",
            ["ESTORE_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
            ["PRESS_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
        });
        return ($"Welcome to Magenta, {first}", html);
    }

    public static (string subject, string html) PasswordReset(string displayName, string resetUrl, int expiryMinutes)
    {
        // The kit's reset email (07) is OTP-based. We send the reset link too via the support line;
        // the primary action is the code. Here we reuse 07 with the code slot showing a short hint
        // and include the link. (Our flow is link-based, so we present the link as the action.)
        var html = R("07-Password-Reset-OTP", new()
        {
            ["OTP_CODE"] = "RESET",
            ["EXPIRY_MINUTES"] = expiryMinutes.ToString(),
            ["RESET_URL"] = resetUrl,
        });
        return ("Your Magenta password reset code", html);
    }

    public static (string subject, string html) PasswordChanged(string displayName, string device, string time)
    {
        var html = R("08-Password-Changed", new()
        {
            ["DEVICE"] = string.IsNullOrWhiteSpace(device) ? "your device" : device,
            ["TIME"] = time,
            ["SECURITY_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/account/security",
        });
        return ("Your Magenta password has changed", html);
    }

    // =====================================================================
    // Order / payment emails
    // =====================================================================

    public static (string subject, string html) PaymentConfirmed(
        string displayName, string orderId, int totalMinor, string currency,
        IReadOnlyList<(string title, int qty)> items, string? deliveryEstimate, string orderUrl)
    {
        var itemRows = (items ?? new List<(string, int)>()).Select(i => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>
        {
            ["name"] = i.title,
            ["detail"] = "",
            ["qty"] = i.qty.ToString(),
            ["amount"] = "",
            ["image"] = Branding.AssetBase.TrimEnd('/') + "/book0.jpg",
        }).ToList();

        var html = R("02-Payment-Confirmed", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["ORDER_URL"] = orderUrl,
            ["ORDER_DATE"] = DateTime.UtcNow.ToString("d MMM yyyy"),
            ["TOTAL"] = Money(totalMinor, currency),
            ["SUBTOTAL"] = Money(totalMinor, currency),
            ["SHIPPING"] = Money(0, currency),
            ["DESTINATION"] = "",
            ["PAYMENT_METHOD"] = "Card",
            ["PAYMENT_ID"] = "",
        }, itemRows);
        return ($"Payment confirmed for order #{orderId}", html);
    }

    public static (string subject, string html) PaymentAdjustment(
        string displayName, string orderId, int amountMinor, string currency, string reason, string payUrl)
    {
        var html = R("03-Payment-Adjustment", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["ORDER_URL"] = payUrl,
            ["BALANCE"] = Money(amountMinor, currency),
            ["SHIPPING"] = Money(amountMinor, currency),
            ["TOTAL"] = Money(amountMinor, currency),
            ["PAID"] = "",
            ["CURRENCY"] = currency,
            ["DESTINATION"] = "",
            ["COURIER"] = "Courier",
            ["ESTIMATE"] = reason,
        });
        return ($"Shipping quote ready for order #{orderId}", html);
    }

    public static (string subject, string html) OrderShipped(
        string displayName, string orderId, string courier, string trackingNumber, string trackingUrl)
    {
        var html = R("15-Order-Shipped", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["COURIER"] = string.IsNullOrWhiteSpace(courier) ? "Courier" : courier,
            ["TRACKING"] = trackingNumber,
            ["TRACKING_URL"] = string.IsNullOrWhiteSpace(trackingUrl) ? "#" : trackingUrl,
            ["ARRIVAL"] = "",
            ["DESTINATION"] = "",
        });
        return ($"Order #{orderId} is on its way", html);
    }

    public static (string subject, string html) ShippingUpdate(
        string displayName, string orderId, string status, string? location, string trackingUrl)
    {
        // Map to the shipped template as a generic update.
        var html = R("15-Order-Shipped", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["COURIER"] = "Courier",
            ["TRACKING"] = status,
            ["TRACKING_URL"] = string.IsNullOrWhiteSpace(trackingUrl) ? "#" : trackingUrl,
            ["ARRIVAL"] = location ?? "",
            ["DESTINATION"] = location ?? "",
        });
        return ($"Shipping update for order #{orderId}", html);
    }

    public static (string subject, string html) OrderDelivered(string displayName, string orderId, string orderUrl)
    {
        var html = R("17-Delivered", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["ORDER_URL"] = orderUrl,
            ["COURIER"] = "Courier",
            ["DELIVERED_AT"] = DateTime.UtcNow.ToString("d MMM yyyy"),
            ["DESTINATION"] = "",
            ["HELP_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/help",
        });
        return ($"Order #{orderId} has been delivered", html);
    }

    public static (string subject, string html) OrderCancelled(
        string displayName, string orderId, int totalMinor, string currency, string orderUrl, string refundNote)
    {
        var html = R("19-Order-Cancelled", new()
        {
            ["FIRST_NAME"] = First(displayName),
            ["ORDER_ID"] = orderId,
            ["ORDER_URL"] = orderUrl,
            ["ORDER_DATE"] = DateTime.UtcNow.ToString("d MMM yyyy"),
            ["TOTAL"] = Money(totalMinor, currency),
            ["REFUND_NOTE"] = refundNote,
            ["REFUND_STATUS"] = string.IsNullOrWhiteSpace(refundNote) ? "No charge was taken." : refundNote,
        });
        return ($"Order #{orderId} has been cancelled", html);
    }

    public static (string subject, string html) RefundIssued(
        string displayName, string orderId, int amountMinor, string currency,
        string refundId, string paymentMethod, string orderUrl)
    {
        var amount = Money(amountMinor, currency);
        var html = R("20-Refund-Issued", new()
        {
            ["ORDER_ID"] = orderId,
            ["ORDER_URL"] = orderUrl,
            ["REFUND_AMOUNT"] = amount,
            ["REFUND_ID"] = refundId,
            ["REFUND_DATE"] = DateTime.UtcNow.ToString("d MMM yyyy"),
            ["PAYMENT_METHOD"] = string.IsNullOrWhiteSpace(paymentMethod) ? "original payment method" : paymentMethod,
        });
        return ($"{amount} refunded for order #{orderId}", html);
    }

    // =====================================================================
    // Marketing emails
    // =====================================================================

    public static (string subject, string html) NewBook(
        string displayName, string title, string author, string? blurb, string bookUrl)
    {
        var html = R("04-New-Book", new()
        {
            ["BOOK_TITLE"] = title,
            ["AUTHOR"] = author,
            ["SUBTITLE"] = blurb ?? "",
            ["BOOK_DESC"] = blurb ?? "",
            ["FORMAT"] = "Paperback",
            ["PRICE"] = "",
            ["COVER"] = Branding.AssetBase.TrimEnd('/') + "/book1.jpg",
            ["AUTHOR_PHOTO"] = Branding.AssetBase.TrimEnd('/') + "/author.jpg",
            ["AUTHOR_URL"] = bookUrl,
            ["PRODUCT_URL"] = bookUrl,
            ["SHOP_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
            ["PREFERENCES_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/preferences",
            ["UNSUBSCRIBE_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/unsubscribe",
        });
        return ($"New on the shelf \u00b7 {title} by {author}", html);
    }

    public static (string subject, string html) Newsletter(string subject, string contentHtml, string? unsubscribeUrl)
    {
        var html = R("05-Newsletter", new()
        {
            ["FIRST_NAME"] = "Reader",
            ["ISSUE"] = subject,
            ["ISSUE_DATE"] = DateTime.UtcNow.ToString("MMMM yyyy"),
            ["CONTENT_HTML"] = contentHtml,
            ["SHOP_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
            ["MEDITATION_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
            ["SHUNYA_URL"] = Branding.SiteBaseUrl.TrimEnd('/'),
            ["PREFERENCES_URL"] = Branding.SiteBaseUrl.TrimEnd('/') + "/preferences",
            ["UNSUBSCRIBE_URL"] = unsubscribeUrl ?? (Branding.SiteBaseUrl.TrimEnd('/') + "/unsubscribe"),
        });
        return (subject, html);
    }

    // =====================================================================
    // Admin alert emails
    // =====================================================================

    public static (string subject, string html) AdminNewPaidOrder(
        string orderId, int subtotalMinor, int shippingMinor, int totalMinor, string currency,
        IReadOnlyList<(string title, int qty)> items)
    {
        var itemRows = (items ?? new List<(string, int)>()).Select(i => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>
        {
            ["name"] = i.title,
            ["detail"] = "",
            ["qty"] = i.qty.ToString(),
            ["amount"] = "",
            ["image"] = Branding.AssetBase.TrimEnd('/') + "/book0.jpg",
        }).ToList();

        var html = R("34-New-Paid-Order", new()
        {
            ["ORDER_ID"] = orderId,
            ["ORDER_DATE"] = DateTime.UtcNow.ToString("d MMM yyyy HH:mm 'UTC'"),
            ["SUBTOTAL"] = Money(subtotalMinor, currency),
            ["SHIPPING"] = Money(shippingMinor, currency),
            ["TOTAL"] = Money(totalMinor, currency),
            ["ADMIN_URL"] = Branding.AdminOrderUrl(orderId),
        }, itemRows);
        return ($"New paid order \u00b7 #{orderId} \u00b7 {Branding.Brand}", html);
    }
}
