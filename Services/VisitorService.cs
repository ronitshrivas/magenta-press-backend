using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Analytics;

namespace MagentaPress.Services;

public interface IVisitorService
{
    /// <summary>Record a single page view. ipAddress and userAgent come from the HTTP request;
    /// the IP is hashed before storage and never kept in raw form.</summary>
    Task RecordAsync(RecordVisitRequest req, string? ipAddress, string? userAgent, string? userId, CancellationToken ct = default);

    Task<VisitorSummaryDto> SummaryAsync(int days, CancellationToken ct = default);
    Task<IReadOnlyList<DailyVisitsDto>> DailyAsync(int days, CancellationToken ct = default);
    Task<IReadOnlyList<TopPageDto>> TopPagesAsync(int days, int limit, CancellationToken ct = default);
    Task<IReadOnlyList<TopReferrerDto>> TopReferrersAsync(int days, int limit, CancellationToken ct = default);
}

/// <summary>
/// Visitor analytics. Records anonymous page views from the storefront and computes
/// aggregate statistics for the admin console. Privacy-conscious: raw IP addresses are
/// never stored — only a salted one-way hash, rotated daily, so distinct visitors can be
/// counted without being identified or tracked over time.
/// </summary>
public class VisitorService : IVisitorService
{
    private readonly AppDbContext _db;

    // A per-process random salt; combined with the date so the hash cannot be reversed to an IP
    // and the same IP does not produce a stable long-term identifier across restarts.
    private static readonly string RuntimeSalt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public VisitorService(AppDbContext db) => _db = db;

    public async Task RecordAsync(RecordVisitRequest req, string? ipAddress, string? userAgent, string? userId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        var visit = new Visit
        {
            Path = Trim(req.Path, 2048),
            Referrer = Trim(req.Referrer, 2048),
            UserAgent = Trim(userAgent, 1024),
            SessionId = Trim(req.SessionId, 100),
            VisitorHash = HashVisitor(ipAddress, userAgent, today),
            UserId = userId,
            CreatedAt = now,
            VisitDate = today
        };

        _db.Visits.Add(visit);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<VisitorSummaryDto> SummaryAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-(days - 1));

        var rangeQuery = _db.Visits.AsNoTracking().Where(v => v.VisitDate >= from);
        var todayQuery = _db.Visits.AsNoTracking().Where(v => v.VisitDate == today);

        return new VisitorSummaryDto
        {
            RangeDays = days,
            TotalVisits = await rangeQuery.LongCountAsync(ct),
            UniqueVisitors = await rangeQuery.Select(v => v.VisitorHash).Distinct().LongCountAsync(ct),
            VisitsToday = await todayQuery.LongCountAsync(ct),
            UniqueVisitorsToday = await todayQuery.Select(v => v.VisitorHash).Distinct().LongCountAsync(ct)
        };
    }

    public async Task<IReadOnlyList<DailyVisitsDto>> DailyAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddDays(-(days - 1));

        // Group by day: total visits and distinct visitors per day.
        var rows = await _db.Visits.AsNoTracking()
            .Where(v => v.VisitDate >= from)
            .GroupBy(v => v.VisitDate)
            .Select(g => new
            {
                Date = g.Key,
                Visits = g.LongCount(),
                Unique = g.Select(x => x.VisitorHash).Distinct().LongCount()
            })
            .ToListAsync(ct);

        var byDate = rows.ToDictionary(r => r.Date, r => r);

        // Fill every day in the range (including zero-visit days) so charts are continuous.
        var result = new List<DailyVisitsDto>();
        for (var d = from; d <= today; d = d.AddDays(1))
        {
            byDate.TryGetValue(d, out var r);
            result.Add(new DailyVisitsDto
            {
                Date = d.ToString("yyyy-MM-dd"),
                Visits = r?.Visits ?? 0,
                UniqueVisitors = r?.Unique ?? 0
            });
        }
        return result;
    }

    public async Task<IReadOnlyList<TopPageDto>> TopPagesAsync(int days, int limit, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        limit = Math.Clamp(limit, 1, 100);
        var from = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-(days - 1));

        return await _db.Visits.AsNoTracking()
            .Where(v => v.VisitDate >= from)
            .GroupBy(v => v.Path)
            .Select(g => new TopPageDto { Path = g.Key, Visits = g.LongCount() })
            .OrderByDescending(x => x.Visits)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TopReferrerDto>> TopReferrersAsync(int days, int limit, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 365);
        limit = Math.Clamp(limit, 1, 100);
        var from = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-(days - 1));

        return await _db.Visits.AsNoTracking()
            .Where(v => v.VisitDate >= from && v.Referrer != null && v.Referrer != "")
            .GroupBy(v => v.Referrer!)
            .Select(g => new TopReferrerDto { Referrer = g.Key, Visits = g.LongCount() })
            .OrderByDescending(x => x.Visits)
            .Take(limit)
            .ToListAsync(ct);
    }

    // ---- helpers ----
    private static string HashVisitor(string? ip, string? userAgent, DateOnly day)
    {
        // Hash IP + user-agent + the day + a runtime salt. The daily component means the same
        // visitor is counted once per day but cannot be followed across days from the hash.
        var material = $"{ip ?? "unknown"}|{userAgent ?? ""}|{day:yyyy-MM-dd}|{RuntimeSalt}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
    }

    private static string? Trim(string? value, int max)
        => string.IsNullOrEmpty(value) ? value : (value.Length <= max ? value : value[..max]);
}
