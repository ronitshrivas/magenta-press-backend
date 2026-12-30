using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>The signed-in customer's eStore cart (separate from the Magenta Press cart).</summary>
[ApiController]
[Authorize]
[Route("api/estore/cart")]
public class EstoreCartController : ControllerBase
{
    private readonly IEstoreCartService _cart;
    private readonly ICurrentUser _current;
    public EstoreCartController(IEstoreCartService cart, ICurrentUser current) { _cart = cart; _current = current; }

    [HttpGet]
    public async Task<ActionResult<EstoreCartDto>> Get(CancellationToken ct)
        => Ok(await _cart.GetAsync(_current.UserId, ct));

    [HttpPost("items")]
    public async Task<ActionResult<EstoreCartDto>> Add(EstoreAddToCartRequest req, CancellationToken ct)
        => Ok(await _cart.AddAsync(_current.UserId, req, ct));

    [HttpPatch("items/{productId}")]
    public async Task<ActionResult<EstoreCartDto>> Update(string productId, EstoreUpdateCartItemRequest req, CancellationToken ct)
        => Ok(await _cart.UpdateAsync(_current.UserId, productId, req.Quantity, ct));

    [HttpDelete("items/{productId}")]
    public async Task<ActionResult<EstoreCartDto>> Remove(string productId, CancellationToken ct)
        => Ok(await _cart.RemoveAsync(_current.UserId, productId, ct));

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        await _cart.ClearAsync(_current.UserId, ct);
        return NoContent();
    }
}
