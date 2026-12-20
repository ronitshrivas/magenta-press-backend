using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

/// <summary>The resolved shipping outcome for a destination country + subtotal.</summary>
public record ShippingResolution(
    bool Serviceable,
    int ShippingMinor,
    int? FreeThresholdMinor,
    string DeliveryEstimate,
    string ZoneName);

public interface IShippingZoneService
{
    /// <summary>
    /// Resolve shipping for a country. currency is "INR" or "USD" and selects which rate to use.
    /// subtotalMinor must be in the SAME currency as the requested rate. Returns Serviceable=false
    /// when the matching zone is marked non-serviceable (checkout should be blocked).
    /// </summary>
    Task<ShippingResolution> ResolveAsync(string? country, string currency, int subtotalMinor, CancellationToken ct = default);

    Task<IReadOnlyList<ShippingZone>> ListAsync(CancellationToken ct = default);
    Task<ShippingZone> UpsertAsync(string actor, ShippingZone zone, CancellationToken ct = default);
    Task DeleteAsync(string actor, int id, CancellationToken ct = default);
}

public class ShippingZoneService : IShippingZoneService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public ShippingZoneService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    public async Task<ShippingResolution> ResolveAsync(string? country, string currency, int subtotalMinor, CancellationToken ct = default)
    {
        var code = CommerceRules.NormalizeCountry(country);
        var zones = await _db.ShippingZones.AsNoTracking().ToListAsync(ct);

        // Find the first zone that lists this country code; else the default catch-all zone.
        var zone = zones.FirstOrDefault(z => !z.IsDefault && z.CountryCodes.Contains(code))
                   ?? zones.FirstOrDefault(z => z.IsDefault);

        // No zones configured at all: treat as serviceable with zero shipping so the store
        // still works before an admin sets zones up (matches the permissive legacy behaviour).
        if (zone is null)
            return new ShippingResolution(true, 0, null, "", "");

        if (!zone.IsServiceable)
            return new ShippingResolution(false, 0, null, zone.DeliveryEstimate, zone.Name);

        var useUsd = string.Equals(currency, "USD", StringComparison.OrdinalIgnoreCase);
        var rate = useUsd ? (zone.RateMinorUsd ?? zone.RateMinor) : zone.RateMinor;

        var shipping = CommerceRules.CalculateShipping(subtotalMinor, rate, zone.FreeShippingThresholdMinor);
        return new ShippingResolution(true, shipping, zone.FreeShippingThresholdMinor, zone.DeliveryEstimate, zone.Name);
    }

    public async Task<IReadOnlyList<ShippingZone>> ListAsync(CancellationToken ct = default)
        => await _db.ShippingZones.AsNoTracking().OrderByDescending(z => z.IsDefault).ThenBy(z => z.Name).ToListAsync(ct);

    public async Task<ShippingZone> UpsertAsync(string actor, ShippingZone zone, CancellationToken ct = default)
    {
        // Normalize country codes to uppercase alpha-2-ish.
        zone.CountryCodes = zone.CountryCodes
            .Select(c => CommerceRules.NormalizeCountry(c))
            .Where(c => c.Length > 0).Distinct().ToList();
        zone.UpdatedAt = DateTime.UtcNow;

        if (zone.Id == 0)
        {
            _db.ShippingZones.Add(zone);
        }
        else
        {
            var existing = await _db.ShippingZones.FirstOrDefaultAsync(z => z.Id == zone.Id, ct)
                ?? throw AppException.NotFound("Shipping zone not found.");
            existing.Name = zone.Name;
            existing.CountryCodes = zone.CountryCodes;
            existing.RateMinor = zone.RateMinor;
            existing.RateMinorUsd = zone.RateMinorUsd;
            existing.FreeShippingThresholdMinor = zone.FreeShippingThresholdMinor;
            existing.DeliveryEstimate = zone.DeliveryEstimate;
            existing.IsServiceable = zone.IsServiceable;
            existing.IsDefault = zone.IsDefault;
            existing.UpdatedAt = zone.UpdatedAt;
            zone = existing;
        }

        // Keep at most one default zone: if this one is default, clear the flag on the others.
        if (zone.IsDefault)
        {
            var others = await _db.ShippingZones.Where(z => z.IsDefault && z.Id != zone.Id).ToListAsync(ct);
            foreach (var o in others) o.IsDefault = false;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "shipping.zone.upserted", $"shipping-zone/{zone.Id}", new { zone.Name, zone.IsDefault }, ct);
        return zone;
    }

    public async Task DeleteAsync(string actor, int id, CancellationToken ct = default)
    {
        var zone = await _db.ShippingZones.FirstOrDefaultAsync(z => z.Id == id, ct)
            ?? throw AppException.NotFound("Shipping zone not found.");
        _db.ShippingZones.Remove(zone);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "shipping.zone.deleted", $"shipping-zone/{id}", null, ct);
    }
}
