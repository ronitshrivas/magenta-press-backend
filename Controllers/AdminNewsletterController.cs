using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Newsletter;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Admin newsletter management. Requires the "customers" capability.</summary>
[ApiController]
[Authorize(Policy = Policies.Customers)]
[Route("api/admin/newsletter")]
public class AdminNewsletterController : ControllerBase
{
    private readonly INewsletterService _newsletter;
    public AdminNewsletterController(INewsletterService newsletter) => _newsletter = newsletter;

    /// <summary>List subscribers (newest first). Set activeOnly=true to exclude unsubscribed.</summary>
    [HttpGet("subscribers")]
    public async Task<ActionResult<PagedResult<SubscriberDto>>> Subscribers(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 100, [FromQuery] bool activeOnly = false, CancellationToken ct = default)
        => Ok(await _newsletter.ListAsync(page, pageSize, activeOnly, ct));
}
