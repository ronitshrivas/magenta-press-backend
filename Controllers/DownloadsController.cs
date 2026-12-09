using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Protected digital downloads and the user's digital library.</summary>
[ApiController]
[Authorize]
[Route("api")]
public class DownloadsController : ControllerBase
{
    private readonly IDownloadService _downloads;
    private readonly ICurrentUser _current;
    public DownloadsController(IDownloadService downloads, ICurrentUser current) { _downloads = downloads; _current = current; }

    /// <summary>The user's digital library (downloadable products from succeeded orders).</summary>
    [HttpGet("account/library")]
    public async Task<ActionResult<IReadOnlyList<LibraryEntry>>> Library(CancellationToken ct)
        => Ok(await _downloads.LibraryAsync(_current.UserId, ct));

    /// <summary>Issue a short-lived, single-use download ticket for a purchased digital product.</summary>
    [HttpPost("downloads/{orderId}/{bookId}")]
    public async Task<ActionResult<DownloadTicketResponse>> Issue(string orderId, string bookId, CancellationToken ct)
    {
        var issued = await _downloads.IssueTicketAsync(_current.UserId, orderId, bookId, ct);
        return Ok(new DownloadTicketResponse
        {
            Url = $"/api/downloads/ticket/{issued.TicketId}",
            ExpiresInSeconds = issued.ExpiresInSeconds
        });
    }

    /// <summary>Redeem a download ticket exactly once. Streams the file (placeholder: see note).</summary>
    [HttpGet("downloads/ticket/{ticketId}")]
    public async Task<IActionResult> Redeem(string ticketId, CancellationToken ct)
    {
        var resolved = await _downloads.RedeemTicketAsync(ticketId, _current.UserId, ct);

        // In a real deployment, stream the object from blob storage (S3/Azure Blob/GCS) at
        // resolved.StoragePath. The storage integration is intentionally left to the owner;
        // here we return the resolved path so the flow is verifiable end-to-end.
        return Ok(new { storagePath = resolved.StoragePath, fileName = resolved.Title });
    }
}
