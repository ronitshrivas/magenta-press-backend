using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Shipping;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin management of shipping zones (country groups + flat rates). Requires the "settings"
/// capability. The storefront prices international shipping from these via the quote endpoint.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Settings)]
[Route("api/admin/shipping-zones")]
public class AdminShippingZonesController : ControllerBase
{
    private readonly IShippingZoneService _zones;
    private readonly ICurrentUser _current;
    public AdminShippingZonesController(IShippingZoneService zones, ICurrentUser current)
    { _zones = zones; _current = current; }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ShippingZone>>> List(CancellationToken ct)
        => Ok(await _zones.ListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<ShippingZone>> Upsert([FromBody] ShippingZoneRequest req, CancellationToken ct)
    {
        var zone = new ShippingZone
        {
            Id = req.Id,
            Name = req.Name,
            CountryCodes = req.CountryCodes,
            RateMinor = req.RateMinor,
            RateMinorUsd = req.RateMinorUsd,
            FreeShippingThresholdMinor = req.FreeShippingThresholdMinor,
            DeliveryEstimate = req.DeliveryEstimate,
            IsServiceable = req.IsServiceable,
            IsDefault = req.IsDefault
        };
        return Ok(await _zones.UpsertAsync(_current.Email, zone, ct));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _zones.DeleteAsync(_current.Email, id, ct);
        return NoContent();
    }
}
