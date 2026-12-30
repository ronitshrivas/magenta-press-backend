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
}
