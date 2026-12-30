using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// eStore admin product management. Requires the "products" capability AND that the admin manages the
/// eStore (enforced by [StoreScope("estore")]). A Magenta Press admin cannot touch eStore products,
/// and vice versa; an unscoped SuperAdmin ("both") can manage either store.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Products)]
[StoreScope(StoreNames.Estore)]
[Route("api/estore/admin/products")]
public class EstoreAdminProductsController : ControllerBase
{
    private readonly IEstoreAdminProductService _products;
    private readonly ICurrentUser _current;
    public EstoreAdminProductsController(IEstoreAdminProductService products, ICurrentUser current)
    { _products = products; _current = current; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<EstoreProductDetailDto>>> List(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 24, [FromQuery] string? q = null, [FromQuery] string? status = null, CancellationToken ct = default)
        => Ok(await _products.ListAsync(page, pageSize, q, status, ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<EstoreProductDetailDto>> Get(string id, CancellationToken ct)
        => Ok(await _products.GetAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<EstoreProductDetailDto>> Create(EstoreProductUpsertRequest req, CancellationToken ct)
        => Ok(await _products.UpsertAsync(_current.Email, req, ct));

    [HttpPut("{id}")]
    public async Task<ActionResult<EstoreProductDetailDto>> Update(string id, EstoreProductUpsertRequest req, CancellationToken ct)
    {
        req.Id = id;
        return Ok(await _products.UpsertAsync(_current.Email, req, ct));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _products.DeleteAsync(_current.Email, id, ct);
        return NoContent();
    }

    [HttpPost("inventory")]
    public async Task<ActionResult<EstoreProductDetailDto>> Inventory(EstoreInventoryRequest req, CancellationToken ct)
        => Ok(await _products.AdjustInventoryAsync(_current.Email, req, ct));
}
