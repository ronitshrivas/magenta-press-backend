using System.Text.Json;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;

namespace MagentaPress.Infrastructure;

public interface IAuditService
{
    Task WriteAsync(string actor, string action, string entity, object? metadata = null, CancellationToken ct = default);
}

/// <summary>Appends an audit record. Mirrors the storefront's writeAudit helper.</summary>
public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    public AuditService(AppDbContext db) => _db = db;

    public async Task WriteAsync(string actor, string action, string entity, object? metadata = null, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            Actor = actor,
            Action = action,
            Entity = entity,
            MetadataJson = metadata is null ? "{}" : JsonSerializer.Serialize(metadata),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);
    }
}
