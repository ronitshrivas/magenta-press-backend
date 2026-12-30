using Microsoft.AspNetCore.Identity;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Domain.Entities;

/// <summary>
/// The application user. Extends ASP.NET Core Identity's IdentityUser (which supplies
/// Email, PasswordHash, security stamp, etc.). The optional <see cref="AdminRole"/>
/// mirrors the storefront's custom-claim role; a null role means an ordinary customer.
/// </summary>
public class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;

    // Set when the account is linked to a Google identity (the Google "sub" claim). Null for
    // password-only accounts. Used to track and (optionally) require re-linking.
    public string? GoogleId { get; set; }

    // The admin role, if any. Ordinary customers have null.
    public AdminRole? AdminRole { get; set; }

    /// <summary>
    /// Which storefront this admin manages. Null means not store-scoped: a SuperAdmin with no
    /// AdminStore can manage BOTH stores; any other admin should have a store set. Customers leave
    /// this null (it only applies to admins). Does not affect customer login, which is store-agnostic.
    /// </summary>
    public Store? AdminStore { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public List<Address> Addresses { get; set; } = new();
    public List<CartItem> CartItems { get; set; } = new();
    public List<WishlistItem> WishlistItems { get; set; } = new();
    public List<Order> Orders { get; set; } = new();
    public List<RefreshToken> RefreshTokens { get; set; } = new();
}

/// <summary>
/// Opaque refresh token persisted per user so access tokens can stay short-lived.
/// A token is valid only while not revoked and not expired.
/// </summary>
public class RefreshToken
{
    public long Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public string TokenHash { get; set; } = string.Empty; // SHA-256 of the raw token
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }

    public bool IsActive => RevokedAt is null && DateTime.UtcNow < ExpiresAt;
}
