using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

[ApiController]
[Authorize]
[Route("api/account/addresses")]
public class AddressesController : ControllerBase
{
    private readonly IAddressService _addresses;
    private readonly ICurrentUser _current;
    public AddressesController(IAddressService addresses, ICurrentUser current) { _addresses = addresses; _current = current; }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AddressDto>>> List(CancellationToken ct)
        => Ok(await _addresses.ListAsync(_current.UserId, ct));

    [HttpPost]
    public async Task<ActionResult<AddressDto>> Create(AddressRequest req, CancellationToken ct)
        => Ok(await _addresses.CreateAsync(_current.UserId, req, ct));

    [HttpPut("{id}")]
    public async Task<ActionResult<AddressDto>> Update(string id, AddressRequest req, CancellationToken ct)
        => Ok(await _addresses.UpdateAsync(_current.UserId, id, req, ct));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _addresses.DeleteAsync(_current.UserId, id, ct);
        return NoContent();
    }
}
