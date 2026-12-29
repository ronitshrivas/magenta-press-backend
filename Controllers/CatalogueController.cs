using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Catalogue;
using MagentaPress.Dtos.Common;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Public, unauthenticated catalogue endpoints: books, categories, languages, series.</summary>
[ApiController]
[Route("api")]
public class CatalogueController : ControllerBase
{
    private readonly ICatalogueService _catalogue;
    public CatalogueController(ICatalogueService catalogue) => _catalogue = catalogue;

    /// <summary>List/search/filter/sort/paginate published products.</summary>
    [HttpGet("books")]
    public async Task<ActionResult<PagedResult<BookSummaryDto>>> List([FromQuery] CatalogueQuery query, CancellationToken ct)
        => Ok(await _catalogue.ListAsync(query, ct));

    /// <summary>Featured products for the homepage.</summary>
    [HttpGet("books/featured")]
    public async Task<ActionResult<IReadOnlyList<BookSummaryDto>>> Featured([FromQuery] int limit = 8, [FromQuery] string? currency = null, CancellationToken ct = default)
        => Ok(await _catalogue.FeaturedAsync(limit, currency, ct));

    /// <summary>Product detail by public slug.</summary>
    [HttpGet("books/{slug}")]
    public async Task<ActionResult<BookDetailDto>> BySlug(string slug, [FromQuery] string? currency, CancellationToken ct)
        => Ok(await _catalogue.GetBySlugAsync(slug, currency, ct));

    /// <summary>All published categories, ordered.</summary>
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> Categories(CancellationToken ct)
        => Ok(await _catalogue.CategoriesAsync(ct));

    /// <summary>All catalogue languages with product counts.</summary>
    [HttpGet("languages")]
    public async Task<ActionResult<IReadOnlyList<LanguageDto>>> Languages(CancellationToken ct)
        => Ok(await _catalogue.LanguagesAsync(ct));

    /// <summary>All book series, for the storefront/admin dropdown.</summary>
    [HttpGet("series")]
    public async Task<ActionResult<IReadOnlyList<SeriesDto>>> Series(CancellationToken ct)
        => Ok(await _catalogue.SeriesAsync(ct));
}
