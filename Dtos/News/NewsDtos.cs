using System.ComponentModel.DataAnnotations;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Dtos.News;

/// <summary>Admin create/update payload for a news post.</summary>
public class NewsPostRequest
{
    [Required, MaxLength(300)] public string Title { get; set; } = string.Empty;
    [MaxLength(300)] public string? Slug { get; set; }   // optional; derived from title if blank
    [MaxLength(1000)] public string Excerpt { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    [MaxLength(2048)] public string CoverImage { get; set; } = string.Empty;
    [MaxLength(200)] public string Author { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public ProductStatus Status { get; set; } = ProductStatus.Draft;
}

/// <summary>Card/list representation of a post.</summary>
public class NewsSummaryDto
{
    public string Id { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Excerpt { get; set; } = string.Empty;
    public string CoverImage { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public ProductStatus Status { get; set; }
    public DateTime? PublishedAt { get; set; }
    public int LikeCount { get; set; }
    public int CommentCount { get; set; }
}

/// <summary>Full post, including body.</summary>
public class NewsDetailDto : NewsSummaryDto
{
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class NewsQuery
{
    public string? Tag { get; set; }
    public string? Q { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
}
