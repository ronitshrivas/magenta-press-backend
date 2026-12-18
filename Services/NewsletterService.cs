using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Newsletter;

namespace MagentaPress.Services;

public interface INewsletterService
{
    Task<SubscribeResultDto> SubscribeAsync(SubscribeRequest req, CancellationToken ct = default);
    Task<bool> UnsubscribeAsync(string token, CancellationToken ct = default);
    Task<PagedResult<SubscriberDto>> ListAsync(int page, int pageSize, bool activeOnly, CancellationToken ct = default);
}

/// <summary>
/// Newsletter subscriptions. Subscribing is public and idempotent: re-subscribing an existing
/// active email is a no-op; re-subscribing a previously-unsubscribed email reactivates it.
/// Listing subscribers is admin-only (enforced at the controller).
/// </summary>
public class NewsletterService : INewsletterService
{
    private readonly AppDbContext _db;
    public NewsletterService(AppDbContext db) => _db = db;

    public async Task<SubscribeResultDto> SubscribeAsync(SubscribeRequest req, CancellationToken ct = default)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var existing = await _db.NewsletterSubscribers.FirstOrDefaultAsync(s => s.Email == email, ct);

        if (existing is not null)
        {
            if (existing.IsActive)
                return new SubscribeResultDto { Subscribed = true, AlreadySubscribed = true, Message = "You're already subscribed." };

            // Reactivate a previously unsubscribed address.
            existing.IsActive = true;
            existing.UnsubscribedAt = null;
            await _db.SaveChangesAsync(ct);
            return new SubscribeResultDto { Subscribed = true, Message = "Welcome back — you're subscribed again." };
        }

        _db.NewsletterSubscribers.Add(new NewsletterSubscriber
        {
            Email = email,
            Source = string.IsNullOrWhiteSpace(req.Source) ? "storefront" : req.Source!.Trim()
        });
        await _db.SaveChangesAsync(ct);
        return new SubscribeResultDto { Subscribed = true, Message = "Thanks for subscribing!" };
    }

    public async Task<bool> UnsubscribeAsync(string token, CancellationToken ct = default)
    {
        var sub = await _db.NewsletterSubscribers.FirstOrDefaultAsync(s => s.UnsubscribeToken == token, ct);
        if (sub is null) return false;
        if (sub.IsActive)
        {
            sub.IsActive = false;
            sub.UnsubscribedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        return true;
    }

    public async Task<PagedResult<SubscriberDto>> ListAsync(int page, int pageSize, bool activeOnly, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);

        var q = _db.NewsletterSubscribers.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(s => s.IsActive);
        q = q.OrderByDescending(s => s.CreatedAt);

        var total = await q.CountAsync(ct);
        var items = await q.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new SubscriberDto
            {
                Id = s.Id, Email = s.Email, IsActive = s.IsActive, Source = s.Source,
                CreatedAt = s.CreatedAt, UnsubscribedAt = s.UnsubscribedAt
            }).ToListAsync(ct);

        return new PagedResult<SubscriberDto> { Items = items, Page = page, PageSize = pageSize, TotalItems = total };
    }
}
