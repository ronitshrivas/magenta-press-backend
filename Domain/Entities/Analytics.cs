namespace MagentaPress.Domain.Entities;

/// <summary>
/// A single recorded visit / page view from the public storefront. Used for visitor
/// analytics. For privacy, the visitor's IP address is never stored in raw form — only a
/// one-way hash is kept, which is enough to count distinct visitors without identifying them.
/// </summary>
public class Visit
{
    public long Id { get; set; }

    /// <summary>The page path that was viewed, e.g. "/shop/books" or "/book/some-slug".</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>Where the visitor came from (the HTTP referrer), if any.</summary>
    public string? Referrer { get; set; }

    /// <summary>The browser/user-agent string, trimmed. Used to distinguish bots and browsers.</summary>
    public string? UserAgent { get; set; }

    /// <summary>A client-supplied anonymous session id (e.g. a random id kept in the browser),
    /// used to group page views from the same browsing session. Not tied to any account.</summary>
    public string? SessionId { get; set; }

    /// <summary>One-way hash of the visitor's IP address (never the raw IP). Lets us count
    /// unique visitors per day without storing personal data.</summary>
    public string VisitorHash { get; set; } = string.Empty;

    /// <summary>The authenticated user's id, if the visitor happened to be logged in. Null for
    /// anonymous visitors (the common case).</summary>
    public string? UserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>The calendar date (UTC) of the visit, denormalised for fast daily grouping.</summary>
    public DateOnly VisitDate { get; set; }
}
