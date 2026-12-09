using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public record IssuedDownload(string TicketId, int ExpiresInSeconds);
public record ResolvedDownload(string StoragePath, string Title);

public interface IDownloadService
{
    /// <summary>Issue a short-lived, single-use download ticket for a purchased digital product.</summary>
    Task<IssuedDownload> IssueTicketAsync(string userId, string orderId, string bookId, CancellationToken ct = default);

    /// <summary>Redeem a ticket exactly once and return the storage path to stream from.</summary>
    Task<ResolvedDownload> RedeemTicketAsync(string ticketId, string userId, CancellationToken ct = default);

    /// <summary>Products the user may download (digital items from succeeded orders) = their library.</summary>
    Task<IReadOnlyList<LibraryEntry>> LibraryAsync(string userId, CancellationToken ct = default);
}

public record LibraryEntry(string OrderId, string BookId, string Title, string Slug, string Image, ProductType Type);

/// <summary>
/// Protected-download logic mirroring the storefront: a user may only get a ticket for a
/// digital product they purchased in a succeeded order, tickets are single-use and expire
/// (default 60s), and the storage path must live under "private-purchases/" with no traversal.
/// </summary>
public class DownloadService : IDownloadService
{
    private readonly AppDbContext _db;
    private readonly int _lifetimeSeconds;

    public DownloadService(AppDbContext db, IOptions<DownloadOptions> options)
    {
        _db = db;
        _lifetimeSeconds = Math.Max(10, options.Value.TicketLifetimeSeconds);
    }

    public async Task<IssuedDownload> IssueTicketAsync(string userId, string orderId, string bookId, CancellationToken ct = default)
    {
        var order = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw AppException.NotFound("Not found.");
        var book = await _db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bookId, ct)
            ?? throw AppException.NotFound("Not found.");

        // Ownership + payment + digital-type checks (physical books are never downloadable).
        var lineIsDigital = order.Items.Any(i => i.BookId == bookId && i.Type != ProductType.PhysicalBook);
        if (order.UserId != userId || order.PaymentStatus != PaymentStatus.Succeeded || !lineIsDigital)
            throw AppException.Forbidden();

        var path = book.DigitalStoragePath;
        if (string.IsNullOrEmpty(path) || !path.StartsWith("private-purchases/") || path.Contains(".."))
            throw AppException.NotFound("Digital file is not configured.");

        var ticket = new DownloadTicket
        {
            UserId = userId, OrderId = orderId, BookId = bookId, StoragePath = path,
            ExpiresAt = DateTime.UtcNow.AddSeconds(_lifetimeSeconds)
        };
        _db.DownloadTickets.Add(ticket);
        await _db.SaveChangesAsync(ct);

        return new IssuedDownload(ticket.Id, _lifetimeSeconds);
    }

    public async Task<ResolvedDownload> RedeemTicketAsync(string ticketId, string userId, CancellationToken ct = default)
    {
        var ticket = await _db.DownloadTickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct)
            ?? throw AppException.NotFound("Download link is invalid.");

        if (ticket.UserId != userId) throw AppException.Forbidden();
        if (!ticket.IsUsable) throw AppException.Conflict("TICKET_EXPIRED", "This download link has expired or was already used.");

        ticket.UsedAt = DateTime.UtcNow; // consume: single-use
        await _db.SaveChangesAsync(ct);

        var title = await _db.Books.AsNoTracking().Where(b => b.Id == ticket.BookId)
            .Select(b => b.Title).FirstOrDefaultAsync(ct) ?? "download";
        return new ResolvedDownload(ticket.StoragePath, title);
    }

    public async Task<IReadOnlyList<LibraryEntry>> LibraryAsync(string userId, CancellationToken ct = default)
    {
        var orders = await _db.Orders.AsNoTracking().Include(o => o.Items)
            .Where(o => o.UserId == userId && o.PaymentStatus == PaymentStatus.Succeeded)
            .ToListAsync(ct);

        return orders
            .SelectMany(o => o.Items
                .Where(i => i.Type != ProductType.PhysicalBook)
                .Select(i => new LibraryEntry(o.Id, i.BookId, i.Title, i.Slug, i.Image, i.Type)))
            .GroupBy(e => e.BookId).Select(g => g.First()) // de-duplicate repeat purchases
            .ToList();
    }
}
