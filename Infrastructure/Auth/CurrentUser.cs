using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MagentaPress.Infrastructure.Auth;

/// <summary>Convenience accessor for the authenticated caller's identity, resolved per request.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    string UserId { get; }
    string Email { get; }
    string? AdminRole { get; }
    /// <summary>The admin's store claim: "magenta_press", "estore", "both", or null for non-admins.</summary>
    string? AdminStore { get; }
    /// <summary>True if this admin may act on the given store (store-scoped, or "both").</summary>
    bool CanManageStore(string store);
}

public class CurrentUser : ICurrentUser
{
    private readonly ClaimsPrincipal _principal;

    public CurrentUser(IHttpContextAccessor accessor)
        => _principal = accessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());

    public bool IsAuthenticated => _principal.Identity?.IsAuthenticated ?? false;

    // The JWT "sub" is mapped to NameIdentifier by the handler; fall back to the raw sub claim.
    public string UserId =>
        _principal.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? _principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? string.Empty;

    public string Email =>
        _principal.FindFirstValue(ClaimTypes.Email)
        ?? _principal.FindFirstValue(JwtRegisteredClaimNames.Email)
        ?? string.Empty;

    public string? AdminRole => _principal.FindFirstValue(CustomClaims.AdminRole);

    public string? AdminStore => _principal.FindFirstValue(CustomClaims.AdminStore);

    public bool CanManageStore(string store)
    {
        var mine = AdminStore;
        if (string.IsNullOrEmpty(mine)) return false;          // not an admin, or no store claim
        if (string.Equals(mine, "both", StringComparison.OrdinalIgnoreCase)) return true; // unscoped super admin
        return string.Equals(mine, store, StringComparison.OrdinalIgnoreCase);
    }
}
