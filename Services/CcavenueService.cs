using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>
/// CCAvenue (Infibeam Avenues) integration helpers: AES-128-CBC encryption/decryption using the
/// merchant Working Key, plus request-string building and response parsing. CCAvenue's scheme:
/// the 16-byte key is the MD5 hash of the Working Key; the IV is a fixed 16-byte sequence
/// (0x00..0x0f); payloads are hex-encoded. This matches CCAvenue's official C# kit.
/// </summary>
public interface ICcavenueService
{
    /// <summary>Build and encrypt the request string CCAvenue expects for a new transaction.
    /// Returns the hex-encoded ciphertext to POST as encRequest, plus the access code and action URL.</summary>
    /// <summary>
    /// Build and encrypt the request string CCAvenue expects. <paramref name="amountMajor"/> is the
    /// amount in major units already expressed in <paramref name="currency"/> (e.g. 175.00). The
    /// caller is responsible for any currency conversion, since CCAvenue's account is INR-only.
    /// </summary>
    CcavenueInitiation BuildRequest(string orderId, decimal amountMajor, string currency, string redirectUrl, string cancelUrl, string? billingName, string? billingEmail);

    /// <summary>Decrypt a CCAvenue encResp (hex ciphertext) into its raw &amp;-separated response string.</summary>
    string Decrypt(string encResponseHex);

    /// <summary>Parse a decrypted CCAvenue response string into a key/value map.</summary>
    IReadOnlyDictionary<string, string> ParseResponse(string decrypted);
}

public record CcavenueInitiation(string EncRequest, string AccessCode, string ActionUrl);

public class CcavenueService : ICcavenueService
{
    private static readonly byte[] InitVector =
        { 0x00,0x01,0x02,0x03,0x04,0x05,0x06,0x07,0x08,0x09,0x0a,0x0b,0x0c,0x0d,0x0e,0x0f };

    private readonly CcavenueOptions _opt;

    public CcavenueService(IOptions<CcavenueOptions> opt) => _opt = opt.Value;

    public CcavenueInitiation BuildRequest(string orderId, decimal amountMajor, string currency,
        string redirectUrl, string cancelUrl, string? billingName, string? billingEmail)
    {
        if (string.IsNullOrWhiteSpace(_opt.MerchantId) || string.IsNullOrWhiteSpace(_opt.AccessCode) || string.IsNullOrWhiteSpace(_opt.WorkingKey))
            throw AppException.Validation("The CCAvenue gateway is not configured.");

        if (amountMajor <= 0m)
            throw AppException.Validation("The payment amount must be greater than zero.");

        // CCAvenue amount is a decimal string in major units (e.g. "67.00"), rounded to 2 dp.
        var amount = decimal.Round(amountMajor, 2, MidpointRounding.AwayFromZero)
            .ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        var sb = new StringBuilder();
        sb.Append("merchant_id=").Append(_opt.MerchantId);
        sb.Append("&order_id=").Append(Uri.EscapeDataString(orderId));
        sb.Append("&amount=").Append(amount);
        sb.Append("&currency=").Append(currency.ToUpperInvariant());
        sb.Append("&redirect_url=").Append(Uri.EscapeDataString(redirectUrl));
        sb.Append("&cancel_url=").Append(Uri.EscapeDataString(cancelUrl));
        sb.Append("&language=EN");
        if (!string.IsNullOrWhiteSpace(billingName))  sb.Append("&billing_name=").Append(Uri.EscapeDataString(billingName));
        if (!string.IsNullOrWhiteSpace(billingEmail)) sb.Append("&billing_email=").Append(Uri.EscapeDataString(billingEmail));

        var enc = Encrypt(sb.ToString());
        var actionUrl = _opt.IsProduction
            ? "https://secure.ccavenue.com/transaction/transaction.do?command=initiateTransaction"
            : "https://test.ccavenue.com/transaction/transaction.do?command=initiateTransaction";
        return new CcavenueInitiation(enc, _opt.AccessCode, actionUrl);
    }

    public string Decrypt(string encResponseHex)
    {
        if (string.IsNullOrWhiteSpace(_opt.WorkingKey))
            throw AppException.Validation("The CCAvenue gateway is not configured.");
        var key = Md5(_opt.WorkingKey);
        var cipher = FromHex(encResponseHex.Trim());
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = key;
        aes.IV = InitVector;
        using var dec = aes.CreateDecryptor();
        var plain = dec.TransformFinalBlock(cipher, 0, cipher.Length);
        return Encoding.UTF8.GetString(plain);
    }

    public IReadOnlyDictionary<string, string> ParseResponse(string decrypted)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in decrypted.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = pair.IndexOf('=');
            if (i <= 0) continue;
            var k = pair[..i];
            var v = Uri.UnescapeDataString(pair[(i + 1)..]);
            map[k] = v;
        }
        return map;
    }

    // ---- crypto helpers (CCAvenue scheme) ----
    private string Encrypt(string plainText)
    {
        var key = Md5(_opt.WorkingKey);
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = key;
        aes.IV = InitVector;
        using var enc = aes.CreateEncryptor();
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var cipher = enc.TransformFinalBlock(bytes, 0, bytes.Length);
        return ToHex(cipher);
    }

    private static byte[] Md5(string s)
    {
        using var md5 = MD5.Create();
        return md5.ComputeHash(Encoding.UTF8.GetBytes(s));
    }

    private static string ToHex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    private static byte[] FromHex(string hex)
    {
        if (hex.Length % 2 != 0) throw AppException.Validation("Malformed CCAvenue response.");
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return bytes;
    }
}

/// <summary>CCAvenue credentials + mode. Bound from the "Ccavenue" config section (env Ccavenue__*).</summary>
public class CcavenueOptions
{
    public const string SectionName = "Ccavenue";
    public string MerchantId { get; set; } = "";
    public string AccessCode { get; set; } = "";
    public string WorkingKey { get; set; } = "";
    /// <summary>"test" or "prod". Decides which CCAvenue host the browser is sent to.</summary>
    public string Mode { get; set; } = "test";
    public bool IsProduction => string.Equals(Mode, "prod", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Public URL CCAvenue redirects the browser to after payment (must be reachable from the
    /// internet, e.g. https://api.mybaato.com/api/payments/ccavenue/callback). Both success and
    /// failure come back here; the handler then redirects to the frontend success/failure page.
    /// If blank, the backend derives it from the incoming request's host.
    /// </summary>
    public string RedirectUrl { get; set; } = "";
    /// <summary>Public URL CCAvenue uses when the customer cancels. Defaults to RedirectUrl when blank.</summary>
    public string CancelUrl { get; set; } = "";
    /// <summary>Frontend base the callback redirects the browser to (e.g. the storefront origin).</summary>
    public string FrontendBaseUrl { get; set; } = "https://www.mybaato.com";
    /// <summary>Frontend path for a successful payment. The order id is appended as ?orderId=.</summary>
    public string SuccessPath { get; set; } = "/checkout/success";
    /// <summary>Frontend path for a failed/cancelled payment. The order id is appended as ?orderId=.</summary>
    public string FailurePath { get; set; } = "/checkout/failed";

    // --- Foreign-currency handling ---
    // CCAvenue's Indian merchant account processes INR only. International orders are priced in
    // USD on this store, so before sending to CCAvenue the USD total is converted to INR using a
    // live exchange rate (see ExchangeRateService). These settings tune that conversion.

    /// <summary>How long (hours) to cache a fetched FX rate before refetching. Min 1. Default 6.</summary>
    public int FxCacheHours { get; set; } = 6;

    /// <summary>HTTP timeout (seconds) for the FX API call. Clamped 2..20. Default 8.</summary>
    public int FxTimeoutSeconds { get; set; } = 8;

    /// <summary>
    /// Fallback INR-per-USD rate used only when the live FX API cannot be reached, so checkout
    /// never fails because of the FX service. Keep this roughly current. Default 83.
    /// </summary>
    public decimal FxFallbackInrPerUsd { get; set; } = 83m;
}
