using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.News;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Public, unauthenticated news/blog endpoints. Only published posts are visible.</summary>
[ApiController]
[Route("api/news")]
public class NewsController : ControllerBase
{
    private readonly INewsService _news;
    public NewsController(INewsService news) => _news = news;

    /// <summary>List published posts (newest first), with optional tag/search filters.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<NewsSummaryDto>>> List([FromQuery] NewsQuery query, CancellationToken ct)
        => Ok(await _news.ListPublishedAsync(query, ct));

    /// <summary>A single published post by slug.</summary>
    [HttpGet("{slug}")]
    public async Task<ActionResult<NewsDetailDto>> BySlug(string slug, CancellationToken ct)
        => Ok(await _news.GetPublishedBySlugAsync(slug, ct));
}
