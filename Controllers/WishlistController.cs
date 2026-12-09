using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Dtos.Commerce;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

[ApiController]
[Authorize]
[Route("api/wishlist")]
public class WishlistController : ControllerBase
{
    private readonly IWishlistService _wishlist;
    private readonly ICurrentUser _current;
    public WishlistController(IWishlistService wishlist, ICurrentUser current) { _wishlist = wishlist; _current = current; }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BookSummaryDto>>> Get(CancellationToken ct)
        => Ok(await _wishlist.GetAsync(_current.UserId, ct));

    /// <summary>Add the product if absent, remove it if present. Returns the new saved state.</summary>
    [HttpPost("toggle")]
    public async Task<ActionResult<object>> Toggle(WishlistToggleRequest req, CancellationToken ct)
        => Ok(new { saved = await _wishlist.ToggleAsync(_current.UserId, req.BookId, ct) });

    [HttpDelete("{bookId}")]
    public async Task<IActionResult> Remove(string bookId, CancellationToken ct)
    {
        await _wishlist.RemoveAsync(_current.UserId, bookId, ct);
        return NoContent();
    }
}
