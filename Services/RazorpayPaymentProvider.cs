using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MagentaPress.Domain.Enums;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>
/// Razorpay payment provider. Razorpay is asynchronous: at checkout we create a Razorpay
/// Order and hand its id to the browser, which completes payment in Razorpay Checkout. The
/// order stays <see cref="PaymentStatus.Pending"/> here; it is confirmed later by a verified
/// webhook (see <c>PaymentWebhookService</c>). The created Razorpay order id is returned as
/// the payment reference so the storefront can open Checkout and the webhook can match it back.
/// </summary>
public class RazorpayPaymentProvider : IPaymentProvider
{
    private readonly PaymentOptions _options;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<RazorpayPaymentProvider> _log;

    public RazorpayPaymentProvider(
        IOptions<PaymentOptions> options,
        IHttpClientFactory httpFactory,
        ILogger<RazorpayPaymentProvider> log)
    {
        _options = options.Value;
        _httpFactory = httpFactory;
        _log = log;
    }

    public string Name => "razorpay";

    public async Task<PaymentResult> ChargeAsync(Domain.Entities.Order order, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.RazorpayKeyId) || string.IsNullOrWhiteSpace(_options.RazorpayKeySecret))
            throw AppException.Validation("The payment gateway is not configured.");

        // Razorpay amounts are in the smallest currency unit (paise for INR), which matches our
        // minor-unit storage exactly. receipt + notes let us trace the order from the dashboard.
        var payload = new Dictionary<string, object?>
        {
            ["amount"] = order.TotalMinor,
            ["currency"] = order.Currency,
            ["receipt"] = order.Id,
            ["notes"] = new Dictionary<string, string> { ["orderId"] = order.Id, ["email"] = order.Email }
        };

        var client = _httpFactory.CreateClient();
        client.BaseAddress = new Uri(_options.RazorpayApiBase.TrimEnd('/') + "/");
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.RazorpayKeyId}:{_options.RazorpayKeySecret}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await client.PostAsync("orders", content, ct);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Razorpay order creation failed for order {OrderId}", order.Id);
            throw AppException.Validation("Could not reach the payment gateway. Please try again.");
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            _log.LogError("Razorpay order creation returned {Status}: {Body}", (int)response.StatusCode, body);
            throw AppException.Validation("The payment gateway rejected the request. Please try again.");
        }

        using var doc = JsonDocument.Parse(body);
        var rzpOrderId = doc.RootElement.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        if (string.IsNullOrEmpty(rzpOrderId))
            throw AppException.Validation("The payment gateway returned an unexpected response.");

        // Order stays pending until the webhook confirms capture; reference is the Razorpay order id.
        return new PaymentResult(PaymentStatus.Pending, Name, rzpOrderId);
    }
}
