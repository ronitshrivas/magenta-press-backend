namespace MagentaPress.Infrastructure.Auth;

/// <summary>Custom JWT claim names used across the API.</summary>
public static class CustomClaims
{
    public const string AdminRole  = "admin_role";   // e.g. "super_admin"
    public const string Capability = "capability";   // repeated: one per granted capability
}
