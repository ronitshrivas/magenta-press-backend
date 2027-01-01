using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MagentaPress.Services;
using MagentaPress.Infrastructure;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;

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
    private readonly ICcavenueService _ccavenue;
    private readonly IExchangeRateService _fx;
    private readonly CcavenueOptions _ccOptions;
    private readonly AppDbContext _db;
    private readonly ILogger<PaymentsController> _log;

    public PaymentsController(
        IPaymentWebhookService webhooks,
        IOptions<PaymentOptions> options,
        ICcavenueService ccavenue,
        IExchangeRateService fx,
        IOptions<CcavenueOptions> ccOptions,
        AppDbContext db,
        ILogger<PaymentsController> log)
    {
        _webhooks = webhooks;
        _options = options.Value;
        _ccavenue = ccavenue;
        _fx = fx;
        _ccOptions = ccOptions.Value;
        _db = db;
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
            : null,
        // For CCAvenue the browser doesn't need a key; it must call /ccavenue/initiate/{orderId}
        // to get the encrypted request, then auto-submit a form to CCAvenue's hosted page.
        ccavenue = string.Equals(_options.Provider, "ccavenue", StringComparison.OrdinalIgnoreCase)
            ? new { initiatePath = "/api/payments/ccavenue/initiate/{orderId}" }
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

    // ---------------------------------------------------------------------------------------------
    // CCAvenue (redirect-based gateway)
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Begin a CCAvenue transaction for an order the caller owns. Returns the encrypted request,
    /// the access code, and CCAvenue's action URL. The browser must build a form with hidden fields
    /// encRequest + access_code and POST it to actionUrl (this redirects the customer to CCAvenue's
    /// hosted payment page). The order must be in a payable state and belong to the signed-in user.
    /// </summary>
    [HttpGet("ccavenue/initiate/{orderId}")]
    [Authorize]
    public async Task<IActionResult> CcavenueInitiate(string orderId, CancellationToken ct)
    {
        if (!string.Equals(_options.Provider, "ccavenue", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "CCAvenue is not the active payment provider." });

        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        var order = await _db.Orders
            .Include(o => o.Address)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return NotFound(new { error = "Order not found." });
        if (!string.IsNullOrEmpty(userId) && !string.Equals(order.UserId, userId, StringComparison.Ordinal))
            return Forbid();
        if (order.PaymentStatus == PaymentStatus.Succeeded)
            return BadRequest(new { error = "This order is already paid." });

        // Public callback CCAvenue redirects back to. Prefer the configured absolute URL; otherwise
        // derive it from the current request host so it still works in dev.
        var redirectUrl = !string.IsNullOrWhiteSpace(_ccOptions.RedirectUrl)
            ? _ccOptions.RedirectUrl
            : $"{Request.Scheme}://{Request.Host}/api/payments/ccavenue/callback";
        var cancelUrl = !string.IsNullOrWhiteSpace(_ccOptions.CancelUrl) ? _ccOptions.CancelUrl : redirectUrl;

        // CCAvenue processes INR only. Convert any non-INR total to INR at a live rate before sending.
        var amountInr = await ToInrMajorAsync(order.TotalMinor, order.Currency, ct);

        var init = _ccavenue.BuildRequest(
            orderId: order.Id,
            amountMajor: amountInr,
            currency: "INR",
            redirectUrl: redirectUrl,
            cancelUrl: cancelUrl,
            billingName: order.Address?.FullName,
            billingEmail: order.Email);

        return Ok(new { encRequest = init.EncRequest, accessCode = init.AccessCode, actionUrl = init.ActionUrl });
    }

    /// <summary>
    /// Begin a CCAvenue transaction for an eStore order the caller owns. Same contract as the Magenta
    /// Press initiate, but looks the order up in the eStore orders table. The browser posts encRequest +
    /// access_code to actionUrl. The shared callback confirms either store's order.
    /// </summary>
    [HttpGet("ccavenue/estore/initiate/{orderId}")]
    [Authorize]
    public async Task<IActionResult> CcavenueInitiateEstore(string orderId, CancellationToken ct)
    {
        if (!string.Equals(_options.Provider, "ccavenue", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "CCAvenue is not the active payment provider." });

        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                     ?? User.FindFirst("sub")?.Value;
        var order = await _db.EstoreOrders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order is null) return NotFound(new { error = "Order not found." });
        if (!string.IsNullOrEmpty(userId) && !string.Equals(order.UserId, userId, StringComparison.Ordinal))
            return Forbid();
        if (order.PaymentStatus == PaymentStatus.Succeeded)
            return BadRequest(new { error = "This order is already paid." });

        var redirectUrl = !string.IsNullOrWhiteSpace(_ccOptions.RedirectUrl)
            ? _ccOptions.RedirectUrl
            : $"{Request.Scheme}://{Request.Host}/api/payments/ccavenue/callback";
        var cancelUrl = !string.IsNullOrWhiteSpace(_ccOptions.CancelUrl) ? _ccOptions.CancelUrl : redirectUrl;

        var amountInr = await ToInrMajorAsync(order.TotalMinor, order.Currency, ct);

        var init = _ccavenue.BuildRequest(
            orderId: order.Id,
            amountMajor: amountInr,
            currency: "INR",
            redirectUrl: redirectUrl,
            cancelUrl: cancelUrl,
            billingName: order.Address?.FullName,
            billingEmail: order.Email);

        return Ok(new { encRequest = init.EncRequest, accessCode = init.AccessCode, actionUrl = init.ActionUrl });
    }

    /// <summary>
    /// CCAvenue redirect callback (public — CCAvenue reaches it directly, no auth). CCAvenue POSTs
    /// an encrypted encResp field. We decrypt it, confirm/fail the order, then redirect the browser
    /// to the frontend success or failure page. Always returns a redirect so the customer lands back
    /// on the storefront even if matching failed.
    /// </summary>
    [HttpPost("ccavenue/callback")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> CcavenueCallback([FromForm(Name = "encResp")] string? encResp, CancellationToken ct)
    {
        CcavenueCallbackResult result;
        try
        {
            result = await _webhooks.HandleCcavenueCallbackAsync(encResp ?? "", ct);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "CCAvenue callback failed to process.");
            result = new CcavenueCallbackResult(false, null, "", "error");
        }

        var frontBase = _ccOptions.FrontendBaseUrl.TrimEnd('/');
        var path = result.Success ? _ccOptions.SuccessPath : _ccOptions.FailurePath;
        var sep = path.Contains('?') ? "&" : "?";
        var orderQuery = string.IsNullOrEmpty(result.OrderId) ? "" : $"{sep}orderId={Uri.EscapeDataString(result.OrderId)}";
        return Redirect($"{frontBase}{path}{orderQuery}");
    }

    /// <summary>
    /// Convert an order total (in minor units of <paramref name="currency"/>) into a major-unit
    /// INR amount suitable for CCAvenue, whose Indian account only processes INR. For INR orders
    /// this is simply TotalMinor/100. For a foreign currency (USD here) it fetches a live INR rate
    /// and multiplies; on FX failure the service returns a configured fallback rate so checkout
    /// never breaks. The customer is charged this INR amount; their bank converts it to their own
    /// currency on their statement.
    /// </summary>
    private async Task<decimal> ToInrMajorAsync(int totalMinor, string currency, CancellationToken ct)
    {
        var major = totalMinor / 100m; // preserves paise/cents (no integer truncation)
        if (string.IsNullOrWhiteSpace(currency) || string.Equals(currency, "INR", StringComparison.OrdinalIgnoreCase))
            return major;

        var inrPerUnit = await _fx.GetInrRateAsync(currency, ct);
        return major * inrPerUnit;
    }
}
