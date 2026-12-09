using MagentaPress.Domain.Enums;

namespace MagentaPress.Infrastructure;

/// <summary>
/// The capability matrix for admin roles, ported from the storefront's auth.ts. A super admin
/// implicitly has every capability. Capabilities are coarse areas: products, orders, content,
/// customers, settings, roles.
/// </summary>
public static class AdminPrivileges
{
    public const string Products  = "products";
    public const string Orders    = "orders";
    public const string Content   = "content";
    public const string Customers = "customers";
    public const string Settings  = "settings";
    public const string Roles     = "roles";

    private static readonly Dictionary<AdminRole, string[]> Matrix = new()
    {
        [AdminRole.SuperAdmin]     = new[] { Products, Orders, Content, Customers, Settings, Roles },
        [AdminRole.Admin]          = new[] { Products, Orders, Content, Customers, Settings },
        [AdminRole.ProductManager] = new[] { Products },
        [AdminRole.OrderManager]   = new[] { Orders, Customers },
        [AdminRole.ContentManager] = new[] { Content, Products }
    };

    public static bool Has(AdminRole role, string capability)
        => role == AdminRole.SuperAdmin || (Matrix.TryGetValue(role, out var caps) && caps.Contains(capability));

    public static IReadOnlyCollection<string> CapabilitiesFor(AdminRole role)
        => Matrix.TryGetValue(role, out var caps) ? caps : Array.Empty<string>();
}
