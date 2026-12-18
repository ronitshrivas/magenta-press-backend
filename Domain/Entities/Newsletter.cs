namespace MagentaPress.Domain.Entities;

/// <summary>
/// A newsletter subscriber. Email is unique (case-insensitive, stored lowercased). An
/// unsubscribe token lets a recipient opt out via a link without authenticating.
/// </summary>
public class NewsletterSubscriber
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;          // false once unsubscribed
    public string UnsubscribeToken { get; set; } = Guid.NewGuid().ToString("N");
    public string Source { get; set; } = "storefront";  // where they subscribed from
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UnsubscribedAt { get; set; }
}
