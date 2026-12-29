using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Admin comment moderation. Requires the "content" capability.</summary>
[ApiController]
[Authorize(Policy = Policies.Content)]
[Route("api/admin/comments")]
public class AdminCommentsController : ControllerBase
{
    private readonly IEngagementService _engagement;
    private readonly ICurrentUser _current;
    public AdminCommentsController(IEngagementService engagement, ICurrentUser current)
    { _engagement = engagement; _current = current; }

    /// <summary>Hide a comment from public view.</summary>
    [HttpPost("{commentId:long}/hide")]
    public async Task<IActionResult> Hide(long commentId, CancellationToken ct)
    {
        await _engagement.SetCommentHiddenAsync(_current.Email, commentId, true, ct);
        return Ok(new { message = "Comment hidden." });
    }

    /// <summary>Restore a previously hidden comment.</summary>
    [HttpPost("{commentId:long}/unhide")]
    public async Task<IActionResult> Unhide(long commentId, CancellationToken ct)
    {
        await _engagement.SetCommentHiddenAsync(_current.Email, commentId, false, ct);
        return Ok(new { message = "Comment restored." });
    }

    /// <summary>Hide a news-post comment from public view.</summary>
    [HttpPost("news/{commentId:long}/hide")]
    public async Task<IActionResult> HideNews(long commentId, CancellationToken ct)
    {
        await _engagement.SetNewsCommentHiddenAsync(_current.Email, commentId, true, ct);
        return Ok(new { message = "News comment hidden." });
    }

    /// <summary>Restore a previously hidden news-post comment.</summary>
    [HttpPost("news/{commentId:long}/unhide")]
    public async Task<IActionResult> UnhideNews(long commentId, CancellationToken ct)
    {
        await _engagement.SetNewsCommentHiddenAsync(_current.Email, commentId, false, ct);
        return Ok(new { message = "News comment restored." });
    }
}
