using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Engagement;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Likes and comments on a news/blog post. Reads (like count, comment list) are public; writing a
/// like, posting a comment, or deleting your own requires authentication. Posts are addressed by
/// their public slug (the same slug used by the news endpoints).
/// </summary>
[ApiController]
[Route("api/news/{slug}")]
public class NewsEngagementController : ControllerBase
{
    private readonly IEngagementService _engagement;
    private readonly ICurrentUser _current;
    public NewsEngagementController(IEngagementService engagement, ICurrentUser current)
    { _engagement = engagement; _current = current; }

    private string? ViewerId => _current.IsAuthenticated ? _current.UserId : null;

    // ---- Likes ----

    /// <summary>Like count for the post, plus whether the current viewer has liked it.</summary>
    [HttpGet("likes")]
    [AllowAnonymous]
    public async Task<ActionResult<NewsLikeStatusDto>> LikeStatus(string slug, CancellationToken ct)
        => Ok(await _engagement.GetNewsLikeStatusAsync(slug, ViewerId, ct));

    /// <summary>Toggle the current user's like on the post. Returns the new status.</summary>
    [HttpPost("likes/toggle")]
    [Authorize]
    public async Task<ActionResult<NewsLikeStatusDto>> ToggleLike(string slug, CancellationToken ct)
        => Ok(await _engagement.ToggleNewsLikeAsync(slug, _current.UserId, ct));

    // ---- Comments ----

    /// <summary>List visible comments for the post (newest first).</summary>
    [HttpGet("comments")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<NewsCommentDto>>> Comments(
        string slug, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _engagement.ListNewsCommentsAsync(slug, ViewerId, page, pageSize, ct));

    /// <summary>Post a comment on the news post (authenticated users).</summary>
    [HttpPost("comments")]
    [Authorize]
    public async Task<ActionResult<NewsCommentDto>> AddComment(string slug, [FromBody] CommentRequest req, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(_current.Email) ? "User" : _current.Email.Split('@')[0];
        return Ok(await _engagement.AddNewsCommentAsync(slug, _current.UserId, name, req, ct));
    }

    /// <summary>Delete one of the current user's own comments.</summary>
    [HttpDelete("comments/{commentId:long}")]
    [Authorize]
    public async Task<IActionResult> DeleteComment(string slug, long commentId, CancellationToken ct)
    {
        await _engagement.DeleteOwnNewsCommentAsync(commentId, _current.UserId, ct);
        return NoContent();
    }
}
