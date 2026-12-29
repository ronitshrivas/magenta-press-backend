using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Engagement;

/// <summary>Like status + count for a product (for the current viewer if authenticated).</summary>
public class LikeStatusDto
{
    public string BookId { get; set; } = string.Empty;
    public int LikeCount { get; set; }
    public bool LikedByMe { get; set; }
}

public class CommentRequest
{
    [Required, MaxLength(4000)] public string Body { get; set; } = string.Empty;
}

public class CommentDto
{
    public long Id { get; set; }
    public string BookId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool Mine { get; set; }           // true if the current viewer wrote it
    public DateTime CreatedAt { get; set; }
}

/// <summary>Like status + count for a news post (for the current viewer if authenticated).</summary>
public class NewsLikeStatusDto
{
    public string NewsId { get; set; } = string.Empty;
    public int LikeCount { get; set; }
    public bool LikedByMe { get; set; }
}

/// <summary>A comment on a news post.</summary>
public class NewsCommentDto
{
    public long Id { get; set; }
    public string NewsId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool Mine { get; set; }
    public DateTime CreatedAt { get; set; }
}
