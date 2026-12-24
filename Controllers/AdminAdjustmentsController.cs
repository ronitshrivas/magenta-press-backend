using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin: shipping adjustments and the financial summary for an order. Requires the "orders"
/// capability. These sit under the order-details resource (spec §4 and §9).
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Orders)]
[Route("api/admin/orders/{orderId}")]
public class AdminAdjustmentsController : ControllerBase
{
    private readonly IAdjustmentService _adjustments;
    private readonly ICurrentUser _current;
    public AdminAdjustmentsController(IAdjustmentService adjustments, ICurrentUser current)
    { _adjustments = adjustments; _current = current; }

    /// <summary>Full financial summary: original/revised totals, adjustments, payments, refunds, outstanding.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<OrderSummaryDto>> Summary(string orderId, CancellationToken ct)
        => Ok(await _adjustments.GetSummaryAsync(orderId, ct));

    /// <summary>Create a shipping adjustment. A positive amount emails a secure payment link; a
    /// negative amount records a refund for the overcharge.</summary>
    [HttpPost("adjustments")]
    public async Task<ActionResult<AdjustmentDto>> Create(string orderId, CreateAdjustmentRequest req, CancellationToken ct)
        => Ok(await _adjustments.CreateAsync(_current.UserId, orderId, req, ct));

    /// <summary>Cancel a still-pending adjustment (voids the outstanding amount and its payment link).</summary>
    [HttpPost("adjustments/{adjustmentId}/cancel")]
    public async Task<ActionResult<AdjustmentDto>> Cancel(string orderId, string adjustmentId, CancellationToken ct)
        => Ok(await _adjustments.CancelAsync(_current.UserId, orderId, adjustmentId, ct));

    /// <summary>Re-send the secure payment-request email for a pending adjustment.</summary>
    [HttpPost("adjustments/{adjustmentId}/resend")]
    public async Task<ActionResult<AdjustmentDto>> Resend(string orderId, string adjustmentId, CancellationToken ct)
        => Ok(await _adjustments.ResendPaymentRequestAsync(_current.UserId, orderId, adjustmentId, ct));
}
