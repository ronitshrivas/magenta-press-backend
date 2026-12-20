using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Checkout and the authenticated user's own orders.</summary>
[ApiController]
[Authorize]
[Route("api")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;
    private readonly ICurrentUser _current;
    public OrdersController(IOrderService orders, ICurrentUser current) { _orders = orders; _current = current; }

    /// <summary>Price the current cart and check pincode serviceability before checkout.</summary>
    [HttpGet("checkout/quote")]
    public async Task<ActionResult<QuoteDto>> Quote([FromQuery] string? pincode, [FromQuery] string? country, [FromQuery] string? currency, CancellationToken ct)
        => Ok(await _orders.QuoteAsync(_current.UserId, pincode, country, currency, ct));

    /// <summary>Place an order from the current cart. Totals and stock are decided server-side.</summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<OrderDto>> Checkout(CheckoutRequest req, CancellationToken ct)
        => Ok(await _orders.CheckoutAsync(_current.UserId, _current.Email, req, ct));

    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> List(CancellationToken ct)
        => Ok(await _orders.ListForUserAsync(_current.UserId, ct));

    [HttpGet("orders/{id}")]
    public async Task<ActionResult<OrderDto>> Get(string id, CancellationToken ct)
        => Ok(await _orders.GetForUserAsync(_current.UserId, id, ct));

    [HttpPost("orders/{id}/cancel")]
    public async Task<ActionResult<OrderDto>> Cancel(string id, CancellationToken ct)
        => Ok(await _orders.RequestCancellationAsync(_current.UserId, id, ct));

    [HttpPost("orders/{id}/return")]
    public async Task<ActionResult<OrderDto>> Return(string id, CancellationToken ct)
        => Ok(await _orders.RequestReturnAsync(_current.UserId, id, ct));
}
