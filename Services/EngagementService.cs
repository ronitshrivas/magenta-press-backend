using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Engagement;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IEngagementService
{
    // Likes
    Task<LikeStatusDto> GetLikeStatusAsync(string bookId, string? userId, CancellationToken ct = default);
    Task<LikeStatusDto> ToggleLikeAsync(string bookId, string userId, CancellationToken ct = default);

    // Comments
    Task<PagedResult<CommentDto>> ListCommentsAsync(string bookId, string? viewerId, int page, int pageSize, CancellationToken ct = default);
    Task<CommentDto> AddCommentAsync(string bookId, string userId, string authorName, CommentRequest req, CancellationToken ct = default);
    Task DeleteOwnCommentAsync(long commentId, string userId, CancellationToken ct = default);
    Task SetCommentHiddenAsync(string actor, long commentId, bool hidden, CancellationToken ct = default);
}

/// <summary>
/// Product likes and comments for authenticated users. Likes are one-per-user-per-book (toggle).
/// Comments are visible immediately; a user may delete their own, and an admin may hide any.
/// </summary>
public class EngagementService : IEngagementService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public EngagementService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    private async Task EnsureBookExistsAsync(string bookId, CancellationToken ct)
    {
        if (!await _db.Books.AnyAsync(b => b.Id == bookId, ct))
            throw AppException.NotFound("Product not found.");
    }

    public async Task<LikeStatusDto> GetLikeStatusAsync(string bookId, string? userId, CancellationToken ct = default)
    {
        var count = await _db.ProductLikes.CountAsync(l => l.BookId == bookId, ct);
        var mine = !string.IsNullOrEmpty(userId)
            && await _db.ProductLikes.AnyAsync(l => l.BookId == bookId && l.UserId == userId, ct);
        return new LikeStatusDto { BookId = bookId, LikeCount = count, LikedByMe = mine };
    }

    public async Task<LikeStatusDto> ToggleLikeAsync(string bookId, string userId, CancellationToken ct = default)
    {
        await EnsureBookExistsAsync(bookId, ct);
        var existing = await _db.ProductLikes.FirstOrDefaultAsync(l => l.BookId == bookId && l.UserId == userId, ct);
        if (existing is null)
            _db.ProductLikes.Add(new ProductLike { BookId = bookId, UserId = userId });
        else
            _db.ProductLikes.Remove(existing);
        await _db.SaveChangesAsync(ct);
        return await GetLikeStatusAsync(bookId, userId, ct);
    }

    public async Task<PagedResult<CommentDto>> ListCommentsAsync(string bookId, string? viewerId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.ProductComments.AsNoTracking()
            .Where(c => c.BookId == bookId && !c.IsHidden)
            .OrderByDescending(c => c.CreatedAt);

        var total = await q.CountAsync(ct);
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new CommentDto
            {
                Id = c.Id, BookId = c.BookId, AuthorName = c.AuthorName, Body = c.Body,
                Mine = viewerId != null && c.UserId == viewerId, CreatedAt = c.CreatedAt
            }).ToListAsync(ct);

        return new PagedResult<CommentDto> { Items = items, Page = page, PageSize = pageSize, TotalItems = total };
    }

    public async Task<CommentDto> AddCommentAsync(string bookId, string userId, string authorName, CommentRequest req, CancellationToken ct = default)
    {
        await EnsureBookExistsAsync(bookId, ct);
        var body = (req.Body ?? "").Trim();
        if (string.IsNullOrEmpty(body)) throw AppException.Validation("Comment cannot be empty.");

        var comment = new ProductComment
        {
            BookId = bookId, UserId = userId,
            AuthorName = string.IsNullOrWhiteSpace(authorName) ? "Anonymous" : authorName,
            Body = body
        };
        _db.ProductComments.Add(comment);
        await _db.SaveChangesAsync(ct);

        return new CommentDto
        {
            Id = comment.Id, BookId = comment.BookId, AuthorName = comment.AuthorName,
            Body = comment.Body, Mine = true, CreatedAt = comment.CreatedAt
        };
    }

    public async Task DeleteOwnCommentAsync(long commentId, string userId, CancellationToken ct = default)
    {
        var comment = await _db.ProductComments.FirstOrDefaultAsync(c => c.Id == commentId, ct)
            ?? throw AppException.NotFound("Comment not found.");
        if (comment.UserId != userId)
            throw AppException.Forbidden("You can only delete your own comment.");
        _db.ProductComments.Remove(comment);
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetCommentHiddenAsync(string actor, long commentId, bool hidden, CancellationToken ct = default)
    {
        var comment = await _db.ProductComments.FirstOrDefaultAsync(c => c.Id == commentId, ct)
            ?? throw AppException.NotFound("Comment not found.");
        comment.IsHidden = hidden;
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, hidden ? "comment.hidden" : "comment.unhidden", $"comment/{commentId}", null, ct);
    }
}
