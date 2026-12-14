using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Analytics;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Public visitor tracking. The storefront calls this (no login required) to record a page
/// view. The visitor's IP is read from the request, hashed by the service, and never stored
/// raw. Returns 202 Accepted — tracking never blocks or fails the caller's page.
/// </summary>
[ApiController]
[Route("api/visits")]
public class VisitsController : ControllerBase
{
    private readonly IVisitorService _visitors;
    private readonly ICurrentUser _current;

    public VisitsController(IVisitorService visitors, ICurrentUser current)
    {
        _visitors = visitors;
        _current = current;
    }

    /// <summary>Record a page view.</summary>
    [HttpPost]
    public async Task<IActionResult> Record(RecordVisitRequest req, CancellationToken ct)
    {
        var ip = GetClientIp();
        var userAgent = Request.Headers.UserAgent.ToString();
        var userId = _current.IsAuthenticated ? _current.UserId : null;

        await _visitors.RecordAsync(req, ip, userAgent, userId, ct);
        return Accepted(new { status = "recorded" });
    }

    // Prefer the real client IP forwarded by the reverse proxy (nginx sets X-Forwarded-For),
    // falling back to the direct connection address.
    private string? GetClientIp()
    {
        var forwarded = Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
            return forwarded.Split(',')[0].Trim();
        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}
