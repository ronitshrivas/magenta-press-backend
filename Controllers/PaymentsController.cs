using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Payment-gateway endpoints. The webhook is public (verified by signature, not by auth) so the
/// gateway can reach it; the config endpoint exposes only the publishable key the browser needs.
/// </summary>
[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentWebhookService _webhooks;
    private readonly PaymentOptions _options;
    private readonly ILogger<PaymentsController> _log;

    public PaymentsController(
        IPaymentWebhookService webhooks,
        IOptions<PaymentOptions> options,
        ILogger<PaymentsController> log)
    {
        _webhooks = webhooks;
        _options = options.Value;
        _log = log;
    }

    /// <summary>
    /// Public checkout configuration for the browser: which provider is active and, for Razorpay,
    /// the publishable key id. Never returns the API secret or webhook secret.
    /// </summary>
    [HttpGet("config")]
    [AllowAnonymous]
    public IActionResult Config() => Ok(new
    {
        provider = _options.Provider,
        razorpayKeyId = string.Equals(_options.Provider, "razorpay", StringComparison.OrdinalIgnoreCase)
            ? _options.RazorpayKeyId
            : null
    });

    /// <summary>
    /// Razorpay webhook receiver. Reads the raw body (the signature is computed over it), verifies
    /// the HMAC signature, de-duplicates by event id, and updates the matching order. Always returns
    /// 200 for a duplicate so the gateway stops retrying.
    /// </summary>
    [HttpPost("razorpay/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> RazorpayWebhook(CancellationToken ct)
    {
        string rawBody;
        using (var reader = new StreamReader(Request.Body))
            rawBody = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
        var eventId = Request.Headers["x-razorpay-event-id"].FirstOrDefault();

        var outcome = await _webhooks.HandleRazorpayAsync(rawBody, signature, eventId, ct);
        _log.LogInformation("Razorpay webhook: {Detail}", outcome.Detail);
        return Ok(new { received = true, outcome.Detail });
    }
}
