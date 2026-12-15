using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Uploads;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin image uploads. General purpose — the returned URL can be used for product covers,
/// content-page images, banners, etc. Requires the "products" capability. Images are stored
/// on the server and served back at /uploads/{file}.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Products)]
[Route("api/admin/uploads")]
public class AdminUploadsController : ControllerBase
{
    private readonly IUploadService _uploads;
    public AdminUploadsController(IUploadService uploads) => _uploads = uploads;

    /// <summary>Upload a single image file (multipart/form-data, field name "file").</summary>
    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)] // a little above the service's 5 MB cap
    public async Task<ActionResult<UploadResultDto>> Upload(IFormFile file, CancellationToken ct)
    {
        var result = await _uploads.SaveImageAsync(file, ct);
        // Build the absolute URL from the current request so the client gets a ready-to-use link.
        result.AbsoluteUrl = $"{Request.Scheme}://{Request.Host}{result.Url}";
        return Ok(result);
    }
}
