using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Admin;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Dtos.Common;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Admin product catalogue management. Requires the "products" capability.</summary>
[ApiController]
[Authorize(Policy = Policies.Products)]
[StoreScope(StoreNames.MagentaPress)]
[Route("api/admin/products")]
public class AdminProductsController : ControllerBase
{
    private readonly IAdminProductService _products;
    private readonly ICurrentUser _current;
    public AdminProductsController(IAdminProductService products, ICurrentUser current)
    { _products = products; _current = current; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<BookDetailDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        [FromQuery] string? q = null, [FromQuery] string? status = null, CancellationToken ct = default)
        => Ok(await _products.ListAsync(page, pageSize, q, status, ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<BookDetailDto>> Get(string id, CancellationToken ct)
        => Ok(await _products.GetAsync(id, ct));

    /// <summary>Create or update a product (upsert by id).</summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<BookDetailDto>> Upsert(string id, AdminBookUpsertRequest req, CancellationToken ct)
    {
        if (req.Id != id) return BadRequest(new ApiError("ID_MISMATCH", "Body id must match the route id."));
        return Ok(await _products.UpsertAsync(_current.UserId, req, ct));
    }

    /// <summary>Soft-delete (unpublish) a product.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Unpublish(string id, CancellationToken ct)
    {
        await _products.UnpublishAsync(_current.UserId, id, ct);
        return NoContent();
    }

    /// <summary>Adjust tracked inventory by a delta.</summary>
    [HttpPost("inventory")]
    public async Task<IActionResult> AdjustInventory(InventoryAdjustRequest req, CancellationToken ct)
    {
        var log = await _products.AdjustInventoryAsync(_current.UserId, req, ct);
        return Ok(new { log.BookId, log.Delta, log.Reason, log.CreatedAt });
    }
}
