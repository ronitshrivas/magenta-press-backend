using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Domain.Entities;
using MagentaPress.Dtos.Admin;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>
/// Admin console endpoints that don't belong to products or orders: dashboard, categories,
/// content pages, CMS/shipping settings, customers/roles, enquiries and the audit log. Each
/// action is guarded by the specific capability it needs.
/// </summary>
[ApiController]
[Authorize] // base: must be an authenticated admin; per-action policies narrow it further
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _admin;
    private readonly ICurrentUser _current;
    public AdminController(IAdminService admin, ICurrentUser current) { _admin = admin; _current = current; }

    // ---- Dashboard ----
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardDto>> Dashboard(CancellationToken ct)
        => Ok(await _admin.DashboardAsync(ct));

    // ---- Categories (products capability) ----
    [HttpGet("categories"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<IReadOnlyList<Category>>> Categories(CancellationToken ct)
        => Ok(await _admin.ListCategoriesAsync(ct));

    [HttpPut("categories/{id}"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<Category>> UpsertCategory(string id, CategoryUpsertRequest req, CancellationToken ct)
    {
        if (req.Id != id) return BadRequest(new { error = "ID_MISMATCH" });
        return Ok(await _admin.UpsertCategoryAsync(_current.UserId, req, ct));
    }

    // ---- Series (products capability): managed list so books avoid free-text typos ----
    [HttpGet("series"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<IReadOnlyList<MagentaPress.Dtos.Catalogue.SeriesDto>>> SeriesList(CancellationToken ct)
        => Ok(await _admin.ListSeriesAsync(ct));

    [HttpPost("series"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<MagentaPress.Dtos.Catalogue.SeriesDto>> CreateSeries(MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct)
        => Ok(await _admin.CreateSeriesAsync(_current.UserId, req, ct));

    // ---- Languages (products capability) ----
    [HttpGet("languages"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<IReadOnlyList<MagentaPress.Dtos.Catalogue.LanguageDto>>> LanguagesList(CancellationToken ct)
        => Ok(await _admin.ListLanguagesAsync(ct));

    [HttpPost("languages"), Authorize(Policy = Policies.Products)]
    public async Task<ActionResult<MagentaPress.Dtos.Catalogue.LanguageDto>> CreateLanguage(MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct)
        => Ok(await _admin.CreateLanguageAsync(_current.UserId, req, ct));

    // ---- Content pages + settings (content capability) ----
    [HttpGet("content"), Authorize(Policy = Policies.Content)]
    public async Task<ActionResult<IReadOnlyList<ContentPage>>> Pages(CancellationToken ct)
        => Ok(await _admin.ListPagesAsync(ct));

    [HttpPut("content/{slug}"), Authorize(Policy = Policies.Content)]
    public async Task<ActionResult<ContentPage>> UpsertPage(string slug, ContentPageUpsertRequest req, CancellationToken ct)
    {
        if (req.Slug != slug) return BadRequest(new { error = "SLUG_MISMATCH" });
        return Ok(await _admin.UpsertPageAsync(_current.UserId, req, ct));
    }

    [HttpGet("settings/cms"), Authorize(Policy = Policies.Settings)]
    public async Task<ActionResult<CmsSettings>> GetCms(CancellationToken ct) => Ok(await _admin.GetCmsAsync(ct));

    [HttpPut("settings/cms"), Authorize(Policy = Policies.Settings)]
    public async Task<ActionResult<CmsSettings>> UpdateCms(CmsSettingsRequest req, CancellationToken ct)
        => Ok(await _admin.UpdateCmsAsync(_current.UserId, req, ct));

    [HttpGet("settings/shipping"), Authorize(Policy = Policies.Settings)]
    public async Task<ActionResult<ShippingSettings>> GetShipping(CancellationToken ct) => Ok(await _admin.GetShippingAsync(ct));

    [HttpPut("settings/shipping"), Authorize(Policy = Policies.Settings)]
    public async Task<ActionResult<ShippingSettings>> UpdateShipping(ShippingSettingsRequest req, CancellationToken ct)
        => Ok(await _admin.UpdateShippingAsync(_current.UserId, req, ct));

    // ---- Customers + roles (customers / roles capabilities) ----
    [HttpGet("customers"), Authorize(Policy = Policies.Customers)]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> Customers([FromQuery] string? q, CancellationToken ct)
        => Ok(await _admin.ListCustomersAsync(q, ct));

    [HttpPost("roles"), Authorize(Policy = Policies.Roles)]
    public async Task<IActionResult> SetRole(SetRoleRequest req, CancellationToken ct)
    {
        await _admin.SetRoleAsync(_current.UserId, req, ct);
        return NoContent();
    }

    // ---- Enquiries (customers capability) ----
    [HttpGet("enquiries"), Authorize(Policy = Policies.Customers)]
    public async Task<ActionResult<IReadOnlyList<Enquiry>>> Enquiries([FromQuery] string? status, CancellationToken ct)
        => Ok(await _admin.ListEnquiriesAsync(status, ct));

    [HttpPost("enquiries/{id}/resolve"), Authorize(Policy = Policies.Customers)]
    public async Task<IActionResult> ResolveEnquiry(string id, CancellationToken ct)
    {
        await _admin.ResolveEnquiryAsync(_current.UserId, id, ct);
        return NoContent();
    }

    // ---- Audit log (settings capability) ----
    [HttpGet("audit"), Authorize(Policy = Policies.Settings)]
    public async Task<ActionResult<IReadOnlyList<AuditLog>>> Audit([FromQuery] int limit = 100, CancellationToken ct = default)
        => Ok(await _admin.ListAuditAsync(limit, ct));
}
