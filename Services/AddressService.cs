using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IAddressService
{
    Task<IReadOnlyList<AddressDto>> ListAsync(string userId, CancellationToken ct = default);
    Task<AddressDto> CreateAsync(string userId, AddressRequest req, CancellationToken ct = default);
    Task<AddressDto> UpdateAsync(string userId, string id, AddressRequest req, CancellationToken ct = default);
    Task DeleteAsync(string userId, string id, CancellationToken ct = default);
}

public class AddressService : IAddressService
{
    private readonly AppDbContext _db;
    public AddressService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<AddressDto>> ListAsync(string userId, CancellationToken ct = default)
        => await _db.Addresses.AsNoTracking().Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .Select(a => ToDto(a)).ToListAsync(ct);

    public async Task<AddressDto> CreateAsync(string userId, AddressRequest req, CancellationToken ct = default)
    {
        var entity = new Address
        {
            UserId = userId, FullName = req.FullName, Phone = req.Phone, Line1 = req.Line1,
            Line2 = req.Line2, City = req.City, State = req.State, Pincode = req.Pincode,
            Country = req.Country, IsDefault = req.IsDefault
        };
        if (req.IsDefault) await ClearDefault(userId, ct);
        _db.Addresses.Add(entity);
        await _db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<AddressDto> UpdateAsync(string userId, string id, AddressRequest req, CancellationToken ct = default)
    {
        var entity = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct)
            ?? throw AppException.NotFound("Address not found.");
        entity.FullName = req.FullName; entity.Phone = req.Phone; entity.Line1 = req.Line1;
        entity.Line2 = req.Line2; entity.City = req.City; entity.State = req.State;
        entity.Pincode = req.Pincode; entity.Country = req.Country;
        if (req.IsDefault && !entity.IsDefault) await ClearDefault(userId, ct);
        entity.IsDefault = req.IsDefault;
        await _db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task DeleteAsync(string userId, string id, CancellationToken ct = default)
    {
        var entity = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId, ct);
        if (entity is not null)
        {
            _db.Addresses.Remove(entity);
            await _db.SaveChangesAsync(ct);
        }
    }

    private async Task ClearDefault(string userId, CancellationToken ct)
        => await _db.Addresses.Where(a => a.UserId == userId && a.IsDefault)
            .ForEachAsync(a => a.IsDefault = false, ct);

    private static AddressDto ToDto(Address a) => new()
    {
        Id = a.Id, FullName = a.FullName, Phone = a.Phone, Line1 = a.Line1, Line2 = a.Line2,
        City = a.City, State = a.State, Pincode = a.Pincode, Country = a.Country, IsDefault = a.IsDefault
    };
}
