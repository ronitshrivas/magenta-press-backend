using System.Text;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.News;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Email;

namespace MagentaPress.Services;

public interface INewsService
{
    // Public (published only)
    Task<PagedResult<NewsSummaryDto>> ListPublishedAsync(NewsQuery query, CancellationToken ct = default);
    Task<NewsDetailDto> GetPublishedBySlugAsync(string slug, CancellationToken ct = default);

    // Admin (all statuses)
    Task<PagedResult<NewsSummaryDto>> AdminListAsync(NewsQuery query, CancellationToken ct = default);
    Task<NewsDetailDto> AdminGetAsync(string id, CancellationToken ct = default);
    Task<NewsDetailDto> CreateAsync(string actor, NewsPostRequest req, CancellationToken ct = default);
    Task<NewsDetailDto> UpdateAsync(string actor, string id, NewsPostRequest req, CancellationToken ct = default);
    Task DeleteAsync(string actor, string id, CancellationToken ct = default);
}

/// <summary>
/// News/blog posts. Public endpoints expose only Published posts; admin endpoints see all.
/// On the first transition to Published, newsletter subscribers are notified (once).
/// </summary>
public class NewsService : INewsService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly INewsletterNotifier _notifier;

    public NewsService(AppDbContext db, IAuditService audit, INewsletterNotifier notifier)
    {
        _db = db; _audit = audit; _notifier = notifier;
    }

    public async Task<PagedResult<NewsSummaryDto>> ListPublishedAsync(NewsQuery query, CancellationToken ct = default)
        => await ListAsync(query, publishedOnly: true, ct);

    public async Task<PagedResult<NewsSummaryDto>> AdminListAsync(NewsQuery query, CancellationToken ct = default)
        => await ListAsync(query, publishedOnly: false, ct);

    private async Task<PagedResult<NewsSummaryDto>> ListAsync(NewsQuery query, bool publishedOnly, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = _db.NewsPosts.AsNoTracking().AsQueryable();
        if (publishedOnly) q = q.Where(p => p.Status == ProductStatus.Published);

        if (!string.IsNullOrWhiteSpace(query.Tag))
            q = q.Where(p => p.Tags.Contains(query.Tag));

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var t = query.Q.ToLower();
            q = q.Where(p => p.Title.ToLower().Contains(t) || p.Excerpt.ToLower().Contains(t));
        }

        // Published feed ordered by publish date; admin list by most recently updated.
        q = publishedOnly
            ? q.OrderByDescending(p => p.PublishedAt)
            : q.OrderByDescending(p => p.UpdatedAt);

        var total = await q.CountAsync(ct);
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var summaries = items.Select(ToSummary).ToList();
        await AttachCountsAsync(summaries, ct);

        return new PagedResult<NewsSummaryDto>
        {
            Items = summaries,
            Page = page, PageSize = pageSize, TotalItems = total
        };
    }

    public async Task<NewsDetailDto> GetPublishedBySlugAsync(string slug, CancellationToken ct = default)
    {
        var post = await _db.NewsPosts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == ProductStatus.Published, ct)
            ?? throw AppException.NotFound("Post not found.");
        var detail = ToDetail(post);
        detail.LikeCount = await _db.NewsLikes.CountAsync(l => l.NewsId == post.Id, ct);
        detail.CommentCount = await _db.NewsComments.CountAsync(c => c.NewsId == post.Id && !c.IsHidden, ct);
        return detail;
    }

    public async Task<NewsDetailDto> AdminGetAsync(string id, CancellationToken ct = default)
    {
        var post = await _db.NewsPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw AppException.NotFound("Post not found.");
        return ToDetail(post);
    }

    public async Task<NewsDetailDto> CreateAsync(string actor, NewsPostRequest req, CancellationToken ct = default)
    {
        var slug = await UniqueSlugAsync(req.Slug, req.Title, null, ct);
        var post = new NewsPost
        {
            Slug = slug, Title = req.Title.Trim(), Excerpt = req.Excerpt, Body = req.Body,
            CoverImage = req.CoverImage, Author = req.Author, Tags = req.Tags, Status = req.Status
        };

        var justPublished = req.Status == ProductStatus.Published;
        if (justPublished) post.PublishedAt = DateTime.UtcNow;

        _db.NewsPosts.Add(post);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "news.created", $"news/{post.Id}", new { post.Slug, post.Status }, ct);

        if (justPublished) await NotifyAsync(post, ct);
        return ToDetail(post);
    }

    public async Task<NewsDetailDto> UpdateAsync(string actor, string id, NewsPostRequest req, CancellationToken ct = default)
    {
        var post = await _db.NewsPosts.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw AppException.NotFound("Post not found.");

        var wasPublished = post.Status == ProductStatus.Published;

        post.Slug = await UniqueSlugAsync(req.Slug, req.Title, post.Id, ct);
        post.Title = req.Title.Trim();
        post.Excerpt = req.Excerpt;
        post.Body = req.Body;
        post.CoverImage = req.CoverImage;
        post.Author = req.Author;
        post.Tags = req.Tags;
        post.Status = req.Status;
        post.UpdatedAt = DateTime.UtcNow;

        var nowPublished = req.Status == ProductStatus.Published;
        var firstPublish = nowPublished && !wasPublished;
        if (firstPublish && post.PublishedAt is null) post.PublishedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "news.updated", $"news/{post.Id}", new { post.Slug, post.Status }, ct);

        // Notify subscribers only on the first time this post becomes published.
        if (firstPublish) await NotifyAsync(post, ct);
        return ToDetail(post);
    }

    public async Task DeleteAsync(string actor, string id, CancellationToken ct = default)
    {
        var post = await _db.NewsPosts.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw AppException.NotFound("Post not found.");
        _db.NewsPosts.Remove(post);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "news.deleted", $"news/{id}", null, ct);
    }

    // Fire the subscriber notification once, and record that we did so.
    private async Task NotifyAsync(NewsPost post, CancellationToken ct)
    {
        if (post.SubscribersNotified) return;
        post.SubscribersNotified = true;
        await _db.SaveChangesAsync(ct);
        _notifier.NotifyNewPost(post.Id); // fire-and-forget; see NewsletterNotifier
    }

    // ---- helpers ----
    // Batch-load like + comment counts for a page of summaries in two grouped queries (no N+1).
    private async Task AttachCountsAsync(List<NewsSummaryDto> items, CancellationToken ct)
    {
        if (items.Count == 0) return;
        var ids = items.Select(i => i.Id).ToList();

        var likeCounts = await _db.NewsLikes.AsNoTracking()
            .Where(l => ids.Contains(l.NewsId))
            .GroupBy(l => l.NewsId)
            .Select(g => new { NewsId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.NewsId, x => x.Count, ct);

        var commentCounts = await _db.NewsComments.AsNoTracking()
            .Where(c => ids.Contains(c.NewsId) && !c.IsHidden)
            .GroupBy(c => c.NewsId)
            .Select(g => new { NewsId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.NewsId, x => x.Count, ct);

        foreach (var item in items)
        {
            item.LikeCount = likeCounts.TryGetValue(item.Id, out var lc) ? lc : 0;
            item.CommentCount = commentCounts.TryGetValue(item.Id, out var cc) ? cc : 0;
        }
    }

    private static NewsSummaryDto ToSummary(NewsPost p) => new()
    {
        Id = p.Id, Slug = p.Slug, Title = p.Title, Excerpt = p.Excerpt, CoverImage = p.CoverImage,
        Author = p.Author, Tags = p.Tags, Status = p.Status, PublishedAt = p.PublishedAt
    };

    private static NewsDetailDto ToDetail(NewsPost p) => new()
    {
        Id = p.Id, Slug = p.Slug, Title = p.Title, Excerpt = p.Excerpt, CoverImage = p.CoverImage,
        Author = p.Author, Tags = p.Tags, Status = p.Status, PublishedAt = p.PublishedAt,
        Body = p.Body, CreatedAt = p.CreatedAt, UpdatedAt = p.UpdatedAt
    };

    // Build a URL-safe slug and guarantee uniqueness (excluding the current post on update).
    private async Task<string> UniqueSlugAsync(string? desired, string title, string? selfId, CancellationToken ct)
    {
        var baseSlug = Slugify(string.IsNullOrWhiteSpace(desired) ? title : desired!);
        if (string.IsNullOrEmpty(baseSlug)) baseSlug = Guid.NewGuid().ToString("N")[..8];

        var slug = baseSlug;
        var n = 2;
        while (await _db.NewsPosts.AnyAsync(p => p.Slug == slug && p.Id != selfId, ct))
            slug = $"{baseSlug}-{n++}";
        return slug;
    }

    private static string Slugify(string input)
    {
        var sb = new StringBuilder();
        foreach (var ch in input.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (ch is ' ' or '-' or '_') sb.Append('-');
        }
        // collapse repeated dashes and trim them
        var slug = sb.ToString();
        while (slug.Contains("--")) slug = slug.Replace("--", "-");
        return slug.Trim('-');
    }
}
