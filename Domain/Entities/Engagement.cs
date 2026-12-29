namespace MagentaPress.Domain.Entities;

/// <summary>A "like" of a product by an authenticated user. One row per (user, book).</summary>
public class ProductLike
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string BookId { get; set; } = string.Empty;
    public Book? Book { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A comment on a product by an authenticated user. Visible immediately (no moderation).</summary>
public class ProductComment
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string BookId { get; set; } = string.Empty;
    public Book? Book { get; set; }

    public string AuthorName { get; set; } = string.Empty; // snapshot of display name at post time
    public string Body { get; set; } = string.Empty;
    public bool IsHidden { get; set; }                     // admin can hide abusive comments
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A like on a news/blog post by an authenticated user (one per user per post).</summary>
public class NewsLike
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string NewsId { get; set; } = string.Empty;
    public NewsPost? News { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A comment on a news/blog post by an authenticated user. Visible immediately; admin can hide.</summary>
public class NewsComment
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }
    public string NewsId { get; set; } = string.Empty;
    public NewsPost? News { get; set; }

    public string AuthorName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsHidden { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
