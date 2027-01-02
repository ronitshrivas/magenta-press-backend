using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// eStore admin order management. Requires the "orders" capability AND that the admin manages the
/// eStore (enforced by [StoreScope("estore")]). Mirrors the Magenta Press admin orders API.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Orders)]
[StoreScope(StoreNames.Estore)]
[Route("api/estore/admin/orders")]
public class EstoreAdminOrdersController : ControllerBase
{
    private readonly IEstoreAdminOrderService _orders;
    private readonly ICurrentUser _current;
    public EstoreAdminOrdersController(IEstoreAdminOrderService orders, ICurrentUser current)
    { _orders = orders; _current = current; }

    /// <summary>List eStore orders, optionally filtered by status.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EstoreOrderDto>>> List(
        [FromQuery] string? status = null, [FromQuery] int limit = 100, CancellationToken ct = default)
        => Ok(await _orders.ListAsync(status, limit, ct));

    /// <summary>View one eStore order.</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<EstoreOrderDto>> Get(string id, CancellationToken ct)
        => Ok(await _orders.GetAsync(id, ct));

    /// <summary>Update an eStore order's status / tracking / cancel-return handling.</summary>
    [HttpPatch("{id}")]
    public async Task<ActionResult<EstoreOrderDto>> Patch(string id, EstoreAdminOrderPatchRequest patch, CancellationToken ct)
        => Ok(await _orders.PatchAsync(_current.Email, id, patch, ct));

    /// <summary>Permanently delete an eStore order. Refused if the order has been paid (cancel it instead).</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _orders.DeleteAsync(_current.Email, id, ct);
        return NoContent();
    }
}
