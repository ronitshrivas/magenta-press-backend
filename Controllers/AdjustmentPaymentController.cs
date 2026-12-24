using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Public, token-secured endpoints that let a customer settle a shipping-adjustment balance from
/// the secure link emailed to them, without needing to be logged in (spec §5). The token is an
/// opaque, high-entropy value tied to a single adjustment.
/// </summary>
[ApiController]
[Route("api/adjustment-payments")]
public class AdjustmentPaymentController : ControllerBase
{
    private readonly IAdjustmentService _adjustments;
    public AdjustmentPaymentController(IAdjustmentService adjustments) => _adjustments = adjustments;

    /// <summary>Resolve an adjustment by its secure token so the payment page can show what is owed.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<AdjustmentDto>> Get([FromQuery] string token, CancellationToken ct)
        => Ok(await _adjustments.GetByTokenAsync(token, ct));

    /// <summary>Begin paying the outstanding balance using the secure token from the email link.</summary>
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<OutstandingPaymentDto>> Pay(PayOutstandingRequest req, CancellationToken ct)
        => Ok(await _adjustments.StartOutstandingPaymentAsync(null, null, req.Token, ct));
}
