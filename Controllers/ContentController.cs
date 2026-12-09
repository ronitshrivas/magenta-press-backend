using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Enums;
using MagentaPress.Infrastructure;

namespace MagentaPress.Controllers;

/// <summary>Public CMS content: published pages, homepage settings.</summary>
[ApiController]
[Route("api/content")]
public class ContentController : ControllerBase
{
    private readonly AppDbContext _db;
    public ContentController(AppDbContext db) => _db = db;

    [HttpGet("pages")]
    public async Task<IActionResult> Pages(CancellationToken ct)
        => Ok(await _db.ContentPages.AsNoTracking().Where(p => p.Status == ProductStatus.Published)
            .OrderBy(p => p.Title).ToListAsync(ct));

    [HttpGet("pages/{slug}")]
    public async Task<IActionResult> Page(string slug, CancellationToken ct)
    {
        var page = await _db.ContentPages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.Status == ProductStatus.Published, ct)
            ?? throw AppException.NotFound("Page not found.");
        return Ok(page);
    }

    [HttpGet("home")]
    public async Task<IActionResult> Home(CancellationToken ct)
    {
        var cms = await _db.CmsSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        return Ok(cms ?? new Domain.Entities.CmsSettings());
    }
}
