using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Analytics;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin visitor analytics. Requires the "settings" capability (operational insight for
/// administrators). Provides summary counts, a daily breakdown, top pages and top referrers.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Settings)]
[Route("api/admin/visitors")]
public class AdminVisitorsController : ControllerBase
{
    private readonly IVisitorService _visitors;
    public AdminVisitorsController(IVisitorService visitors) => _visitors = visitors;

    /// <summary>Headline numbers over the last N days (default 30): total and unique visitors,
    /// plus today's figures.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<VisitorSummaryDto>> Summary([FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await _visitors.SummaryAsync(days, ct));

    /// <summary>Visits and unique visitors per day over the last N days (for charts).</summary>
    [HttpGet("daily")]
    public async Task<ActionResult<IReadOnlyList<DailyVisitsDto>>> Daily([FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await _visitors.DailyAsync(days, ct));

    /// <summary>The most-visited pages over the last N days.</summary>
    [HttpGet("top-pages")]
    public async Task<ActionResult<IReadOnlyList<TopPageDto>>> TopPages(
        [FromQuery] int days = 30, [FromQuery] int limit = 10, CancellationToken ct = default)
        => Ok(await _visitors.TopPagesAsync(days, limit, ct));

    /// <summary>The top referring sources over the last N days.</summary>
    [HttpGet("top-referrers")]
    public async Task<ActionResult<IReadOnlyList<TopReferrerDto>>> TopReferrers(
        [FromQuery] int days = 30, [FromQuery] int limit = 10, CancellationToken ct = default)
        => Ok(await _visitors.TopReferrersAsync(days, limit, ct));
}
