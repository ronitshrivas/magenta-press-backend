using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>
/// A news article / blog post, addressed by slug. Published posts are visible publicly;
/// drafts are admin-only. When a post is first published, newsletter subscribers are notified.
/// </summary>
public class NewsPost
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Excerpt { get; set; } = string.Empty;   // short summary for lists/cards
    public string Body { get; set; } = string.Empty;      // full article (HTML or markdown)
    public string CoverImage { get; set; } = string.Empty; // URL from the upload endpoint
    public string Author { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();

    public ProductStatus Status { get; set; } = ProductStatus.Draft;

    // Set the first time the post transitions to Published. Used to (a) order the feed and
    // (b) ensure subscribers are emailed only once, on that first publish.
    public DateTime? PublishedAt { get; set; }
    public bool SubscribersNotified { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
