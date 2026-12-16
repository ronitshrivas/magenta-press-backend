namespace MagentaPress.Seed;

/// <summary>Bound from the "Seed" config section. Controls the initial admin account and
/// where to find the catalogue JSON to import.</summary>
public class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; set; } = true;

    // The first super-admin, created if no user with this email exists.
    public string AdminEmail { get; set; } = "admin@magentapress.local";
    public string AdminPassword { get; set; } = "ChangeMe!2026";
    public string AdminDisplayName { get; set; } = "Store Admin";

    // When true, and the admin user already exists, its password is reset to AdminPassword
    // on startup. Leave false for normal deploys so app-side password changes are not
    // reverted. Set true for a single deploy to force a new password, then set back to false.
    public bool AdminPasswordReset { get; set; } = false;

    // Optional path to a products.json exported from the storefront's research/data.
    // When present and readable, the 72-book catalogue is imported. Otherwise a tiny
    // sample set is seeded so the API is immediately usable.
    public string? CatalogueJsonPath { get; set; }
    public string? CategoriesJsonPath { get; set; }
    public string? LanguagesJsonPath { get; set; }
}
