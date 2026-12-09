using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>The authenticated user's server-side cart.</summary>
[ApiController]
[Authorize]
[Route("api/cart")]
public class CartController : ControllerBase
{
    private readonly ICartService _cart;
    private readonly ICurrentUser _current;
    public CartController(ICartService cart, ICurrentUser current) { _cart = cart; _current = current; }

    [HttpGet]
    public async Task<ActionResult<CartDto>> Get(CancellationToken ct) => Ok(await _cart.GetAsync(_current.UserId, ct));

    [HttpPost("items")]
    public async Task<ActionResult<CartDto>> Add(AddToCartRequest req, CancellationToken ct)
        => Ok(await _cart.AddAsync(_current.UserId, req, ct));

    [HttpPatch("items/{bookId}")]
    public async Task<ActionResult<CartDto>> Update(string bookId, UpdateCartItemRequest req, CancellationToken ct)
        => Ok(await _cart.UpdateAsync(_current.UserId, bookId, req.Quantity, ct));

    [HttpDelete("items/{bookId}")]
    public async Task<ActionResult<CartDto>> Remove(string bookId, CancellationToken ct)
        => Ok(await _cart.RemoveAsync(_current.UserId, bookId, ct));

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        await _cart.ClearAsync(_current.UserId, ct);
        return NoContent();
    }
}
