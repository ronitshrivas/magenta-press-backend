using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Infrastructure.Email;

public interface INewsletterNotifier
{
    /// <summary>
    /// Queue a background job that emails all active subscribers about a newly published post.
    /// Returns immediately; sending happens off the request thread.
    /// </summary>
    void NotifyNewPost(string postId);
}

/// <summary>
/// Fire-and-forget newsletter notifier. Spawns a background task that opens its own DI scope
/// (so it can use the scoped DbContext safely after the request has ended), loads active
/// subscribers, and sends each an email with an unsubscribe link. Failures are logged, not thrown.
/// </summary>
public class NewsletterNotifier : INewsletterNotifier
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly EmailOptions _opt;
    private readonly ILogger<NewsletterNotifier> _logger;

    public NewsletterNotifier(IServiceScopeFactory scopeFactory, IOptions<EmailOptions> opt, ILogger<NewsletterNotifier> logger)
    {
        _scopeFactory = scopeFactory; _opt = opt.Value; _logger = logger;
    }

    public void NotifyNewPost(string postId)
    {
        // Intentionally not awaited: run on a background thread so publish returns immediately.
        _ = Task.Run(() => SendAllAsync(postId));
    }

    private async Task SendAllAsync(string postId)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

            var post = await db.NewsPosts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId);
            if (post is null || post.Status != ProductStatus.Published)
            {
                _logger.LogWarning("Newsletter: post {PostId} not found or not published; skipping.", postId);
                return;
            }

            var subscribers = await db.NewsletterSubscribers.AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => new { s.Email, s.UnsubscribeToken })
                .ToListAsync();

            if (subscribers.Count == 0)
            {
                _logger.LogInformation("Newsletter: no active subscribers for post {Slug}.", post.Slug);
                return;
            }

            var subject = $"New from Magenta Press: {post.Title}";
            var sent = 0;
            foreach (var sub in subscribers)
            {
                var html = BuildHtml(post.Title, post.Excerpt, post.Slug, sub.UnsubscribeToken);
                if (await sender.SendAsync(sub.Email, subject, html)) sent++;
            }
            _logger.LogInformation("Newsletter: sent post {Slug} to {Sent}/{Total} subscribers.", post.Slug, sent, subscribers.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Newsletter: unexpected failure notifying for post {PostId}.", postId);
        }
    }

    private string BuildHtml(string title, string excerpt, string slug, string unsubToken)
    {
        var postUrl = $"{_opt.SiteBaseUrl}/news/{Uri.EscapeDataString(slug)}";
        var unsubUrl = $"{_opt.SiteBaseUrl}/newsletter/unsubscribe?token={Uri.EscapeDataString(unsubToken)}";
        return $@"
<div style=""font-family:Arial,sans-serif;max-width:560px;margin:auto"">
  <h2>{WebUtility(title)}</h2>
  <p>{WebUtility(excerpt)}</p>
  <p><a href=""{postUrl}"" style=""color:#b2008f"">Read the full post &rarr;</a></p>
  <hr style=""border:none;border-top:1px solid #eee;margin:24px 0"">
  <p style=""font-size:12px;color:#888"">
    You are receiving this because you subscribed to Magenta Press updates.
    <a href=""{unsubUrl}"">Unsubscribe</a>.
  </p>
</div>";
    }

    // Local alias to keep HtmlEncode usage terse and safe.
    private static string WebUtility(string s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
}
