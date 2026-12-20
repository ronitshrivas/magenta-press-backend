using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Seed;

/// <summary>
/// Idempotent database seeder. On startup (when Seed:Enabled) it ensures: a super-admin user,
/// default CMS + shipping settings, the category and language sets, and a catalogue. If a
/// products.json path is configured and readable, the full 72-book catalogue is imported;
/// otherwise a small sample is created so the API is immediately explorable.
/// </summary>
public class DatabaseSeeder
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _users;
    private readonly SeedOptions _options;
    private readonly ILogger<DatabaseSeeder> _logger;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public DatabaseSeeder(AppDbContext db, UserManager<AppUser> users, IOptions<SeedOptions> options, ILogger<DatabaseSeeder> logger)
    {
        _db = db;
        _users = users;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken ct = default)
    {
        await SeedAdminAsync(ct);
        await SeedSettingsAsync(ct);
        await SeedShippingZonesAsync(ct);
        await SeedCategoriesAsync(ct);
        await SeedLanguagesAsync(ct);
        await SeedCatalogueAsync(ct);
        _logger.LogInformation("Seeding complete.");
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var existing = await _users.FindByEmailAsync(_options.AdminEmail);
        if (existing is not null)
        {
            if (_options.AdminPasswordReset)
            {
                var token = await _users.GeneratePasswordResetTokenAsync(existing);
                var reset = await _users.ResetPasswordAsync(existing, token, _options.AdminPassword);
                if (reset.Succeeded)
                    _logger.LogWarning("Reset password for existing admin {Email} (AdminPasswordReset=true)", _options.AdminEmail);
                else
                    _logger.LogWarning("Could not reset admin password: {Errors}", string.Join("; ", reset.Errors.Select(e => e.Description)));
            }
            return;
        }
        var admin = new AppUser
        {
            UserName = _options.AdminEmail,
            Email = _options.AdminEmail,
            EmailConfirmed = true,
            DisplayName = _options.AdminDisplayName,
            AdminRole = AdminRole.SuperAdmin
        };
        var result = await _users.CreateAsync(admin, _options.AdminPassword);
        if (result.Succeeded) _logger.LogInformation("Created super-admin {Email}", _options.AdminEmail);
        else _logger.LogWarning("Could not create admin: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    private async Task SeedSettingsAsync(CancellationToken ct)
    {
        if (!await _db.CmsSettings.AnyAsync(ct))
            _db.CmsSettings.Add(new CmsSettings
            {
                Id = 1,
                Announcement = "Free shipping on orders over INR 1000.",
                HeroEyebrow = "MagentaPress",
                HeroTitle = "Books across 15 languages",
                HeroBody = "A living catalogue of works by Sri M and selected authors."
            });

        if (!await _db.ShippingSettings.AnyAsync(ct))
            _db.ShippingSettings.Add(new ShippingSettings
            {
                Id = 1,
                BaseRateMinor = 5000,
                FreeShippingThresholdMinor = 100000,
                DeliveryEstimate = "Dispatched in 2-4 business days.",
                PreviewAcceptAnySixDigitPin = true
            });

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedShippingZonesAsync(CancellationToken ct)
    {
        if (await _db.ShippingZones.AnyAsync(ct)) return;

        _db.ShippingZones.AddRange(
            new ShippingZone
            {
                Name = "Domestic (India)",
                CountryCodes = new() { "IN" },
                RateMinor = 5000,                 // INR 50
                RateMinorUsd = null,
                FreeShippingThresholdMinor = 100000, // free over INR 1000
                DeliveryEstimate = "Dispatched in 2-4 business days.",
                IsServiceable = true,
                IsDefault = false
            },
            new ShippingZone
            {
                Name = "South Asia",
                CountryCodes = new() { "NP", "BD", "LK", "BT" },
                RateMinor = 80000,                // INR 800
                RateMinorUsd = 1000,              // USD 10.00
                FreeShippingThresholdMinor = null,
                DeliveryEstimate = "7-14 business days.",
                IsServiceable = true,
                IsDefault = false
            },
            new ShippingZone
            {
                Name = "Rest of world",
                CountryCodes = new(),             // catch-all
                RateMinor = 200000,               // INR 2000
                RateMinorUsd = 2500,              // USD 25.00
                FreeShippingThresholdMinor = null,
                DeliveryEstimate = "10-21 business days.",
                IsServiceable = true,
                IsDefault = true
            });

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedCategoriesAsync(CancellationToken ct)
    {
        if (await _db.Categories.AnyAsync(ct)) return;

        var imported = ReadJson<List<ImportCategory>>(_options.CategoriesJsonPath);
        if (imported is { Count: > 0 })
        {
            foreach (var c in imported)
                _db.Categories.Add(new Category
                {
                    Id = c.Id, Name = c.Name, Slug = c.Slug, Description = c.Description,
                    ProductCount = c.ProductCount, Order = c.Order ?? 999,
                    SourceStatus = c.SourceStatus, SourceUrl = c.SourceUrl
                });
        }
        else
        {
            // Default category set matching the storefront.
            _db.Categories.AddRange(
                new Category { Id = "books", Name = "Books", Slug = "books", Description = "Books by Sri M and selected authors.", Order = 1 },
                new Category { Id = "audio-cds", Name = "Audio CDs", Slug = "audio-cds", Description = "Audio CDs", Order = 2 },
                new Category { Id = "dvds", Name = "DVDs", Slug = "dvds", Description = "DVDs", Order = 3 },
                new Category { Id = "usb", Name = "USB", Slug = "usb", Description = "USB", Order = 4 },
                new Category { Id = "digital-downloads", Name = "Digital Downloads", Slug = "digital-downloads", Description = "Digital downloads", Order = 5 });
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedLanguagesAsync(CancellationToken ct)
    {
        if (await _db.Languages.AnyAsync(ct)) return;
        var names = new[]
        {
            "Assamese","Bengali","English","German","Gujarati","Hindi","Italian","Kannada",
            "Malayalam","Marathi","Oriya","Punjabi","Spanish","Tamil","Telugu"
        };
        foreach (var n in names) _db.Languages.Add(new Language { Name = n });
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedCatalogueAsync(CancellationToken ct)
    {
        if (await _db.Books.AnyAsync(ct)) return;

        var imported = ReadJson<List<ImportProduct>>(_options.CatalogueJsonPath);
        var products = imported is { Count: > 0 } ? imported : SampleProducts();

        // Make sure every referenced category exists (import data may reference ids not in the default set).
        var existingCategoryIds = await _db.Categories.Select(c => c.Id).ToListAsync(ct);
        foreach (var missing in products.Select(p => p.Category).Distinct().Where(id => !existingCategoryIds.Contains(id)))
        {
            _db.Categories.Add(new Category { Id = missing, Name = missing, Slug = missing, Description = missing });
            existingCategoryIds.Add(missing);
        }
        await _db.SaveChangesAsync(ct);

        foreach (var p in products)
        {
            var book = new Book
            {
                Id = p.Id, Slug = p.Slug, Title = p.Title, ShortDescription = p.ShortDescription,
                Description = p.Description, Author = p.Author, Publisher = p.Publisher, Isbn10 = p.Isbn10,
                Isbn13 = p.Isbn13, Edition = p.Edition, Pages = p.Pages, Binding = p.Binding,
                Type = ParseEnum(p.Type, ProductType.PhysicalBook), CategoryId = p.Category,
                CategoryPath = p.CategoryPath, Collection = p.Collection, Series = p.Series,
                SeriesCode = p.SeriesCode, Language = p.Language, Currency = p.Currency, Price = p.Price,
                PriceMinor = p.PriceMinor, PriceUsd = p.PriceUsd, PriceMinorUsd = p.PriceMinorUsd,
                Mrp = p.Mrp, Sku = p.Sku, ProductCode = p.ProductCode,
                Availability = ParseEnum(p.Availability, Availability.Available), Stock = p.Stock,
                TrackInventory = p.TrackInventory, ShippingNote = p.ShippingNote, SourceImages = p.SourceImages,
                Image = p.Image, BackImage = p.BackImage, Images = p.Images, Status = ParseEnum(p.Status, ProductStatus.Published),
                Featured = p.Featured, SearchText = p.SearchText, SourceUrl = p.SourceUrl,
                Editions = p.Editions.Select(e => new Edition
                {
                    EditionKey = e.Id, Slug = e.Slug, Title = e.Title, Language = e.Language
                }).ToList()
            };
            _db.Books.Add(book);
        }
        await _db.SaveChangesAsync(ct);

        // Refresh category product counts.
        foreach (var cat in await _db.Categories.ToListAsync(ct))
            cat.ProductCount = await _db.Books.CountAsync(b => b.CategoryId == cat.Id && b.Status == ProductStatus.Published, ct);

        // Refresh language product counts.
        foreach (var lang in await _db.Languages.ToListAsync(ct))
            lang.ProductCount = await _db.Books.CountAsync(b => b.Language == lang.Name && b.Status == ProductStatus.Published, ct);

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Seeded {Count} products.", products.Count);
    }

    // A minimal, self-contained sample used when no catalogue JSON is provided.
    private static List<ImportProduct> SampleProducts() => new()
    {
        new ImportProduct
        {
            Id = "8304", Slug = "the-journey-continues-punjabi-tjcp", Title = "The Journey Continues - Punjabi",
            ShortDescription = "The Journey Continues - Punjabi", Description = "A continuation of the author's memoir.",
            Author = "Sri M", Publisher = "MagentaPress", Type = "physical_book", Category = "books",
            CategoryPath = new() { "Shop", "Books", "Latest Books" }, Collection = "Sri-M",
            Series = "The Journey Continues", SeriesCode = "TJCP", Language = "Punjabi", Price = 390,
            PriceMinor = 39000, PriceUsd = 5.00m, PriceMinorUsd = 500, Mrp = 390, Sku = "58381", ProductCode = "LBFBYW4A2D",
            Availability = "available", Status = "published", Featured = true, Image = "/images/placeholder.jpg"
        },
        new ImportProduct
        {
            Id = "8305", Slug = "apprenticed-to-a-himalayan-master-english", Title = "Apprenticed to a Himalayan Master",
            ShortDescription = "A yogi's autobiography", Description = "The author's account of his spiritual journey.",
            Author = "Sri M", Publisher = "MagentaPress", Type = "physical_book", Category = "books",
            CategoryPath = new() { "Shop", "Books" }, Collection = "Sri-M", Series = "Apprenticed",
            SeriesCode = "AHM", Language = "English", Price = 450, PriceMinor = 45000, PriceUsd = 6.00m, PriceMinorUsd = 600, Mrp = 499,
            Sku = "58382", Availability = "available", Status = "published", Featured = true,
            TrackInventory = true, Stock = 120, Image = "/images/placeholder.jpg"
        },
        new ImportProduct
        {
            Id = "8306", Slug = "the-little-guide-digital-english", Title = "The Little Guide (Digital)",
            ShortDescription = "A short digital companion", Description = "A downloadable PDF companion.",
            Author = "Sri M", Publisher = "MagentaPress", Type = "ebook", Category = "digital-downloads",
            CategoryPath = new() { "Shop", "Digital Downloads" }, Language = "English", Price = 150,
            PriceMinor = 15000, PriceUsd = 2.00m, PriceMinorUsd = 200, Sku = "58383", Availability = "available", Status = "published",
            Image = "/images/placeholder.jpg"
        }
    };

    private static T? ReadJson<T>(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return default;
        try { return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json); }
        catch { return default; }
    }

    private static TEnum ParseEnum<TEnum>(string wire, TEnum fallback) where TEnum : struct, Enum
    {
        // Convert "physical_book" / "price-asc" style wire values to PascalCase for Enum parsing.
        var pascal = string.Concat(wire.Split('_', '-')
            .Select(p => p.Length == 0 ? p : char.ToUpper(p[0]) + p[1..]));
        return Enum.TryParse<TEnum>(pascal, true, out var value) ? value : fallback;
    }
}
