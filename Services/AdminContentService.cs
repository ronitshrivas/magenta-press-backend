using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Admin;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IAdminService
{
    // Categories
    Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken ct = default);
    Task<Category> UpsertCategoryAsync(string actor, CategoryUpsertRequest req, CancellationToken ct = default);

    // Catalogue terms: managed series + languages (so books reference a controlled list, not free text).
    Task<IReadOnlyList<MagentaPress.Dtos.Catalogue.SeriesDto>> ListSeriesAsync(CancellationToken ct = default);
    Task<MagentaPress.Dtos.Catalogue.SeriesDto> CreateSeriesAsync(string actor, MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct = default);
    Task<IReadOnlyList<MagentaPress.Dtos.Catalogue.LanguageDto>> ListLanguagesAsync(CancellationToken ct = default);
    Task<MagentaPress.Dtos.Catalogue.LanguageDto> CreateLanguageAsync(string actor, MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct = default);

    // Content pages + CMS/shipping settings
    Task<IReadOnlyList<ContentPage>> ListPagesAsync(CancellationToken ct = default);
    Task<ContentPage> UpsertPageAsync(string actor, ContentPageUpsertRequest req, CancellationToken ct = default);
    Task<CmsSettings> GetCmsAsync(CancellationToken ct = default);
    Task<CmsSettings> UpdateCmsAsync(string actor, CmsSettingsRequest req, CancellationToken ct = default);
    Task<ShippingSettings> GetShippingAsync(CancellationToken ct = default);
    Task<ShippingSettings> UpdateShippingAsync(string actor, ShippingSettingsRequest req, CancellationToken ct = default);

    // Customers + roles
    Task<IReadOnlyList<CustomerDto>> ListCustomersAsync(string? q, CancellationToken ct = default);
    Task SetRoleAsync(string actor, SetRoleRequest req, CancellationToken ct = default);

    // Enquiries
    Task<IReadOnlyList<Enquiry>> ListEnquiriesAsync(string? status, CancellationToken ct = default);
    Task ResolveEnquiryAsync(string actor, string id, CancellationToken ct = default);

    // Audit + dashboard
    Task<IReadOnlyList<AuditLog>> ListAuditAsync(int limit, CancellationToken ct = default);
    Task<AdminDashboardDto> DashboardAsync(CancellationToken ct = default);
}

public class AdminService : IAdminService
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly IAuditService _audit;
    public AdminService(AppDbContext db, UserManager<AppUser> users, IAuditService audit)
    { _db = db; _users = users; _audit = audit; }

    // ---- Categories ----
    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(CancellationToken ct = default)
        => await _db.Categories.AsNoTracking().OrderBy(c => c.Order).ThenBy(c => c.Name).ToListAsync(ct);

    public async Task<Category> UpsertCategoryAsync(string actor, CategoryUpsertRequest req, CancellationToken ct = default)
    {
        var cat = await _db.Categories.FirstOrDefaultAsync(c => c.Id == req.Id, ct);
        var isNew = cat is null;
        cat ??= new Category { Id = req.Id };
        cat.Name = req.Name; cat.Slug = req.Slug; cat.Description = req.Description;
        cat.Order = req.Order; cat.Status = req.Status;
        if (isNew) _db.Categories.Add(cat);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "category.saved", $"categories/{cat.Id}", new { cat.Name }, ct);
        return cat;
    }

    // ---- Catalogue terms: Series ----
    public async Task<IReadOnlyList<MagentaPress.Dtos.Catalogue.SeriesDto>> ListSeriesAsync(CancellationToken ct = default)
        => await _db.SeriesList.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new MagentaPress.Dtos.Catalogue.SeriesDto { Id = x.Id, Name = x.Name, Code = x.Code, ProductCount = x.ProductCount })
            .ToListAsync(ct);

    public async Task<MagentaPress.Dtos.Catalogue.SeriesDto> CreateSeriesAsync(string actor, MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct = default)
    {
        var name = (req.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) throw AppException.Validation("Series name is required.");

        // Reject a case-insensitive duplicate so "Harry Potter" and "harry potter " don't both get created.
        var existing = await _db.SeriesList.FirstOrDefaultAsync(x => x.Name.ToLower() == name.ToLower(), ct);
        if (existing is not null) throw AppException.Conflict("SERIES_EXISTS", $"A series named \"{existing.Name}\" already exists.");

        var entity = new Series { Name = name, Code = (req.Code ?? "").Trim() };
        _db.SeriesList.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "series.created", $"series/{entity.Id}", new { entity.Name }, ct);
        return new MagentaPress.Dtos.Catalogue.SeriesDto { Id = entity.Id, Name = entity.Name, Code = entity.Code, ProductCount = 0 };
    }

    // ---- Catalogue terms: Languages ----
    public async Task<IReadOnlyList<MagentaPress.Dtos.Catalogue.LanguageDto>> ListLanguagesAsync(CancellationToken ct = default)
        => await _db.Languages.AsNoTracking().OrderBy(l => l.Name)
            .Select(l => new MagentaPress.Dtos.Catalogue.LanguageDto { Name = l.Name, ProductCount = l.ProductCount })
            .ToListAsync(ct);

    public async Task<MagentaPress.Dtos.Catalogue.LanguageDto> CreateLanguageAsync(string actor, MagentaPress.Dtos.Catalogue.CatalogueTermCreateRequest req, CancellationToken ct = default)
    {
        var name = (req.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) throw AppException.Validation("Language name is required.");

        var existing = await _db.Languages.FirstOrDefaultAsync(l => l.Name.ToLower() == name.ToLower(), ct);
        if (existing is not null) throw AppException.Conflict("LANGUAGE_EXISTS", $"A language named \"{existing.Name}\" already exists.");

        var entity = new Language { Name = name, Code = (req.Code ?? "").Trim() };
        _db.Languages.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "language.created", $"languages/{entity.Id}", new { entity.Name }, ct);
        return new MagentaPress.Dtos.Catalogue.LanguageDto { Name = entity.Name, ProductCount = 0 };
    }

    // ---- Content pages ----
    public async Task<IReadOnlyList<ContentPage>> ListPagesAsync(CancellationToken ct = default)
        => await _db.ContentPages.AsNoTracking().OrderBy(p => p.Title).ToListAsync(ct);

    public async Task<ContentPage> UpsertPageAsync(string actor, ContentPageUpsertRequest req, CancellationToken ct = default)
    {
        var page = await _db.ContentPages.FirstOrDefaultAsync(p => p.Slug == req.Slug, ct);
        var isNew = page is null;
        page ??= new ContentPage { Slug = req.Slug };
        page.Title = req.Title; page.Content = req.Content; page.ShortDescription = req.ShortDescription;
        page.SourceUrl = req.SourceUrl; page.Status = req.Status; page.UpdatedAt = DateTime.UtcNow;
        if (isNew) _db.ContentPages.Add(page);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "page.saved", $"pages/{page.Slug}", new { page.Title }, ct);
        return page;
    }

    // ---- CMS / shipping settings (singletons, Id = 1) ----
    public async Task<CmsSettings> GetCmsAsync(CancellationToken ct = default)
        => await _db.CmsSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new CmsSettings();

    public async Task<CmsSettings> UpdateCmsAsync(string actor, CmsSettingsRequest req, CancellationToken ct = default)
    {
        var s = await _db.CmsSettings.FirstOrDefaultAsync(ct);
        var isNew = s is null;
        s ??= new CmsSettings { Id = 1 };
        s.Announcement = req.Announcement; s.HeroEyebrow = req.HeroEyebrow; s.HeroTitle = req.HeroTitle;
        s.HeroBody = req.HeroBody; s.FeaturedProductIds = req.FeaturedProductIds;
        if (isNew) _db.CmsSettings.Add(s);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "cms.updated", "settings/cms", null, ct);
        return s;
    }

    public async Task<ShippingSettings> GetShippingAsync(CancellationToken ct = default)
        => await _db.ShippingSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new ShippingSettings();

    public async Task<ShippingSettings> UpdateShippingAsync(string actor, ShippingSettingsRequest req, CancellationToken ct = default)
    {
        var s = await _db.ShippingSettings.FirstOrDefaultAsync(ct);
        var isNew = s is null;
        s ??= new ShippingSettings { Id = 1 };
        s.BaseRateMinor = req.BaseRateMinor; s.FreeShippingThresholdMinor = req.FreeShippingThresholdMinor;
        s.ServiceablePincodes = req.ServiceablePincodes; s.DeliveryEstimate = req.DeliveryEstimate;
        s.PreviewAcceptAnySixDigitPin = req.PreviewAcceptAnySixDigitPin;
        if (isNew) _db.ShippingSettings.Add(s);
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "shipping.updated", "settings/shipping", null, ct);
        return s;
    }

    // ---- Customers / roles ----
    public async Task<IReadOnlyList<CustomerDto>> ListCustomersAsync(string? q, CancellationToken ct = default)
    {
        var query = _users.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.ToLower();
            query = query.Where(u => (u.Email ?? "").ToLower().Contains(term) || u.DisplayName.ToLower().Contains(term));
        }
        var users = await query.OrderByDescending(u => u.CreatedAt).Take(500).ToListAsync(ct);
        var orderCounts = await _db.Orders.GroupBy(o => o.UserId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return users.Select(u => new CustomerDto
        {
            Id = u.Id, Email = u.Email ?? "", DisplayName = u.DisplayName, Phone = u.PhoneNumber,
            Role = u.AdminRole is AdminRole r ? RoleWire(r) : null,
            OrderCount = orderCounts.GetValueOrDefault(u.Id), CreatedAt = u.CreatedAt
        }).ToList();
    }

    public async Task SetRoleAsync(string actor, SetRoleRequest req, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(req.UserId) ?? throw AppException.NotFound("User not found.");
        user.AdminRole = string.IsNullOrWhiteSpace(req.Role) ? null : ParseRole(req.Role);
        // Store scope: only applies to admins. Demotion to customer clears it.
        if (user.AdminRole is null)
            user.AdminStore = null;
        else if (!string.IsNullOrWhiteSpace(req.Store))
            user.AdminStore = req.Store.Trim().ToLowerInvariant() switch
            {
                "estore" => MagentaPress.Domain.Enums.Store.Estore,
                "magenta_press" => MagentaPress.Domain.Enums.Store.MagentaPress,
                _ => throw AppException.Validation("Store must be 'magenta_press' or 'estore'.")
            };
        // (If Store is omitted on an existing admin, their current store is left unchanged.)
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded) throw AppException.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));
        await _audit.WriteAsync(actor, "role.set", $"users/{user.Id}", new { role = req.Role ?? "customer", store = req.Store }, ct);
    }

    // ---- Enquiries ----
    public async Task<IReadOnlyList<Enquiry>> ListEnquiriesAsync(string? status, CancellationToken ct = default)
    {
        var query = _db.Enquiries.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<EnquiryStatus>(Cap(status), true, out var st))
            query = query.Where(e => e.Status == st);
        return await query.OrderByDescending(e => e.CreatedAt).Take(500).ToListAsync(ct);
    }

    public async Task ResolveEnquiryAsync(string actor, string id, CancellationToken ct = default)
    {
        var e = await _db.Enquiries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw AppException.NotFound("Enquiry not found.");
        e.Status = EnquiryStatus.Resolved;
        await _db.SaveChangesAsync(ct);
        await _audit.WriteAsync(actor, "enquiry.resolved", $"enquiries/{id}", null, ct);
    }

    // ---- Audit + dashboard ----
    public async Task<IReadOnlyList<AuditLog>> ListAuditAsync(int limit, CancellationToken ct = default)
        => await _db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);

    public async Task<AdminDashboardDto> DashboardAsync(CancellationToken ct = default)
        => new()
        {
            TotalProducts = await _db.Books.CountAsync(b => b.Status != ProductStatus.Deleted, ct),
            PublishedProducts = await _db.Books.CountAsync(b => b.Status == ProductStatus.Published, ct),
            TotalOrders = await _db.Orders.CountAsync(ct),
            PendingOrders = await _db.Orders.CountAsync(o => o.Status == OrderStatus.PaymentPending || o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Processing, ct),
            TotalCustomers = await _users.Users.CountAsync(ct),
            RevenueMinor = await _db.Orders.Where(o => o.PaymentStatus == PaymentStatus.Succeeded).SumAsync(o => (long)o.TotalMinor, ct),
            OpenEnquiries = await _db.Enquiries.CountAsync(e => e.Status == EnquiryStatus.New, ct)
        };

    private static string Cap(string v) => string.IsNullOrEmpty(v) ? v : char.ToUpper(v[0]) + v[1..];

    private static AdminRole ParseRole(string wire) => wire switch
    {
        "super_admin" => AdminRole.SuperAdmin,
        "admin" => AdminRole.Admin,
        "product_manager" => AdminRole.ProductManager,
        "order_manager" => AdminRole.OrderManager,
        "content_manager" => AdminRole.ContentManager,
        _ => throw AppException.Validation($"Unknown role '{wire}'.")
    };

    private static string RoleWire(AdminRole role) => role switch
    {
        AdminRole.SuperAdmin => "super_admin",
        AdminRole.Admin => "admin",
        AdminRole.ProductManager => "product_manager",
        AdminRole.OrderManager => "order_manager",
        AdminRole.ContentManager => "content_manager",
        _ => "admin"
    };
}
