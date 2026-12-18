using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Common;
using MagentaPress.Dtos.News;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin news/blog management. Requires the "content" capability. Covers all statuses
/// (draft + published). Images are uploaded via POST /api/admin/uploads and the returned
/// URL is stored on the post's CoverImage.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Content)]
[Route("api/admin/news")]
public class AdminNewsController : ControllerBase
{
    private readonly INewsService _news;
    private readonly ICurrentUser _current;
    public AdminNewsController(INewsService news, ICurrentUser current) { _news = news; _current = current; }

    [HttpGet]
    public async Task<ActionResult<PagedResult<NewsSummaryDto>>> List([FromQuery] NewsQuery query, CancellationToken ct)
        => Ok(await _news.AdminListAsync(query, ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<NewsDetailDto>> Get(string id, CancellationToken ct)
        => Ok(await _news.AdminGetAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<NewsDetailDto>> Create([FromBody] NewsPostRequest req, CancellationToken ct)
        => Ok(await _news.CreateAsync(_current.Email, req, ct));

    [HttpPut("{id}")]
    public async Task<ActionResult<NewsDetailDto>> Update(string id, [FromBody] NewsPostRequest req, CancellationToken ct)
        => Ok(await _news.UpdateAsync(_current.Email, id, req, ct));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _news.DeleteAsync(_current.Email, id, ct);
        return NoContent();
    }
}
