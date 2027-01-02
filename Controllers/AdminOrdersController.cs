using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Admin;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Admin order management. Requires the "orders" capability.</summary>
[ApiController]
[Authorize(Policy = Policies.Orders)]
[Route("api/admin/orders")]
public class AdminOrdersController : ControllerBase
{
    private readonly IAdminOrderService _orders;
    private readonly ICurrentUser _current;
    public AdminOrdersController(IAdminOrderService orders, ICurrentUser current)
    { _orders = orders; _current = current; }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> List(
        [FromQuery] string? status = null, [FromQuery] int limit = 200, CancellationToken ct = default)
        => Ok(await _orders.ListAsync(status, limit, ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<OrderDto>> Get(string id, CancellationToken ct)
        => Ok(await _orders.GetAsync(id, ct));

    /// <summary>Update status, tracking, or cancellation/return flags (validated transitions).</summary>
    [HttpPatch("{id}")]
    public async Task<ActionResult<OrderDto>> Patch(string id, AdminOrderPatchRequest patch, CancellationToken ct)
        => Ok(await _orders.PatchAsync(_current.UserId, id, patch, ct));

    /// <summary>Permanently delete an order. Refused if the order has been paid (cancel it instead).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _orders.DeleteAsync(_current.UserId, id, ct);
        return NoContent();
    }
}
