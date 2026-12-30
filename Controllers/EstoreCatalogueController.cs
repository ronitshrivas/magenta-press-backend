using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.Estore;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Public, unauthenticated eStore catalogue. Completely separate from the Magenta Press books catalogue.</summary>
[ApiController]
[Route("api/estore")]
public class EstoreCatalogueController : ControllerBase
{
    private readonly IEstoreCatalogueService _catalogue;
    public EstoreCatalogueController(IEstoreCatalogueService catalogue) => _catalogue = catalogue;

    /// <summary>List/search/filter/sort/paginate published eStore products.</summary>
    [HttpGet("products")]
    public async Task<ActionResult<PagedResult<EstoreProductSummaryDto>>> List([FromQuery] EstoreCatalogueQuery query, CancellationToken ct)
        => Ok(await _catalogue.ListAsync(query, ct));

    /// <summary>Featured eStore products.</summary>
    [HttpGet("products/featured")]
    public async Task<ActionResult<IReadOnlyList<EstoreProductSummaryDto>>> Featured([FromQuery] int limit = 8, [FromQuery] string? currency = null, CancellationToken ct = default)
        => Ok(await _catalogue.FeaturedAsync(limit, currency, ct));

    /// <summary>eStore product detail by slug.</summary>
    [HttpGet("products/{slug}")]
    public async Task<ActionResult<EstoreProductDetailDto>> BySlug(string slug, [FromQuery] string? currency, CancellationToken ct)
        => Ok(await _catalogue.GetBySlugAsync(slug, currency, ct));

    /// <summary>Distinct eStore categories (from published products).</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<string>>> Categories(CancellationToken ct)
        => Ok(await _catalogue.CategoriesAsync(ct));
}
