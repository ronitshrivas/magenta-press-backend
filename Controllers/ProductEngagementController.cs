using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Engagement;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Product likes and comments. Reads (like count, comment list) are public; writing a like,
/// posting a comment, or deleting your own requires authentication. Books are addressed by
/// their product id (the same id used elsewhere in the catalogue).
/// </summary>
[ApiController]
[Route("api/products/{bookId}")]
public class ProductEngagementController : ControllerBase
{
    private readonly IEngagementService _engagement;
    private readonly ICurrentUser _current;
    public ProductEngagementController(IEngagementService engagement, ICurrentUser current)
    { _engagement = engagement; _current = current; }

    private string? ViewerId => _current.IsAuthenticated ? _current.UserId : null;

    // ---- Likes ----

    /// <summary>Like count for the product, plus whether the current viewer has liked it.</summary>
    [HttpGet("likes")]
    [AllowAnonymous]
    public async Task<ActionResult<LikeStatusDto>> LikeStatus(string bookId, CancellationToken ct)
        => Ok(await _engagement.GetLikeStatusAsync(bookId, ViewerId, ct));

    /// <summary>Toggle the current user's like on the product. Returns the new status.</summary>
    [HttpPost("likes/toggle")]
    [Authorize]
    public async Task<ActionResult<LikeStatusDto>> ToggleLike(string bookId, CancellationToken ct)
        => Ok(await _engagement.ToggleLikeAsync(bookId, _current.UserId, ct));

    // ---- Comments ----

    /// <summary>List visible comments for the product (newest first).</summary>
    [HttpGet("comments")]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResult<CommentDto>>> Comments(
        string bookId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await _engagement.ListCommentsAsync(bookId, ViewerId, page, pageSize, ct));

    /// <summary>Post a comment on the product (authenticated users).</summary>
    [HttpPost("comments")]
    [Authorize]
    public async Task<ActionResult<CommentDto>> AddComment(string bookId, [FromBody] CommentRequest req, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(_current.Email) ? "User" : _current.Email.Split('@')[0];
        return Ok(await _engagement.AddCommentAsync(bookId, _current.UserId, name, req, ct));
    }

    /// <summary>Delete one of the current user's own comments.</summary>
    [HttpDelete("comments/{commentId:long}")]
    [Authorize]
    public async Task<IActionResult> DeleteComment(string bookId, long commentId, CancellationToken ct)
    {
        await _engagement.DeleteOwnCommentAsync(commentId, _current.UserId, ct);
        return NoContent();
    }
}
