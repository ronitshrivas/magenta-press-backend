using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Newsletter;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Public newsletter endpoints: subscribe and unsubscribe.</summary>
[ApiController]
[Route("api/newsletter")]
public class NewsletterController : ControllerBase
{
    private readonly INewsletterService _newsletter;
    public NewsletterController(INewsletterService newsletter) => _newsletter = newsletter;

    /// <summary>Subscribe an email address. Idempotent — safe to call repeatedly.</summary>
    [HttpPost("subscribe")]
    public async Task<ActionResult<SubscribeResultDto>> Subscribe([FromBody] SubscribeRequest req, CancellationToken ct)
        => Ok(await _newsletter.SubscribeAsync(req, ct));

    /// <summary>Unsubscribe via the token embedded in newsletter emails.</summary>
    [HttpGet("unsubscribe")]
    public async Task<IActionResult> Unsubscribe([FromQuery] string token, CancellationToken ct)
    {
        var ok = await _newsletter.UnsubscribeAsync(token, ct);
        return ok ? Ok(new { message = "You have been unsubscribed." })
                  : NotFound(new { message = "Invalid or expired unsubscribe link." });
    }
}
