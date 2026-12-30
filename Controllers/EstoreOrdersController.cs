using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Estore;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>eStore checkout + the signed-in customer's eStore orders (separate from Magenta Press orders).</summary>
[ApiController]
[Authorize]
[Route("api/estore")]
public class EstoreOrdersController : ControllerBase
{
    private readonly IEstoreOrderService _orders;
    private readonly ICurrentUser _current;
    public EstoreOrdersController(IEstoreOrderService orders, ICurrentUser current) { _orders = orders; _current = current; }

    /// <summary>Quote shipping + total for the current eStore cart and destination.</summary>
    [HttpGet("checkout/quote")]
    public async Task<ActionResult<MagentaPress.Dtos.Commerce.QuoteDto>> Quote(
        [FromQuery] string? pincode, [FromQuery] string? country, [FromQuery] string? currency, CancellationToken ct)
        => Ok(await _orders.QuoteAsync(_current.UserId, pincode, country, currency, ct));

    /// <summary>Place an eStore order from the current eStore cart.</summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<EstoreOrderDto>> Checkout(EstoreCheckoutRequest req, CancellationToken ct)
        => Ok(await _orders.CheckoutAsync(_current.UserId, _current.Email, req, ct));

    /// <summary>List the customer's own eStore orders.</summary>
    [HttpGet("orders")]
    public async Task<ActionResult<IReadOnlyList<EstoreOrderDto>>> List(CancellationToken ct)
        => Ok(await _orders.ListAsync(_current.UserId, ct));

    /// <summary>Get one of the customer's eStore orders.</summary>
    [HttpGet("orders/{id}")]
    public async Task<ActionResult<EstoreOrderDto>> Get(string id, CancellationToken ct)
        => Ok(await _orders.GetAsync(_current.UserId, id, ct));

    /// <summary>Request cancellation of an eStore order (before it ships).</summary>
    [HttpPost("orders/{id}/cancel")]
    public async Task<ActionResult<EstoreOrderDto>> Cancel(string id, CancellationToken ct)
        => Ok(await _orders.RequestCancellationAsync(_current.UserId, id, ct));

    /// <summary>Request a return for a delivered eStore order.</summary>
    [HttpPost("orders/{id}/return")]
    public async Task<ActionResult<EstoreOrderDto>> Return(string id, CancellationToken ct)
        => Ok(await _orders.RequestReturnAsync(_current.UserId, id, ct));
}
