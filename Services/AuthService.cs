using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Auth;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Auth;

namespace MagentaPress.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest req, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(string rawRefreshToken, CancellationToken ct = default);
    Task LogoutAsync(string userId, string rawRefreshToken, CancellationToken ct = default);
    Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken ct = default);
    Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest req, CancellationToken ct = default);
    Task ChangePasswordAsync(string userId, ChangePasswordRequest req, CancellationToken ct = default);
}

/// <summary>
/// Handles registration, login, token refresh and profile management using ASP.NET Core
/// Identity for password hashing/validation and <see cref="ITokenService"/> for JWTs.
/// </summary>
public class AuthService : IAuthService
{
    private readonly UserManager<AppUser> _users;
    private readonly ITokenService _tokens;
    private readonly AppDbContext _db;

    public AuthService(UserManager<AppUser> users, ITokenService tokens, AppDbContext db)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest req, CancellationToken ct = default)
    {
        var existing = await _users.FindByEmailAsync(req.Email);
        if (existing is not null) throw AppException.Conflict("EMAIL_IN_USE", "An account with this email already exists.");

        var user = new AppUser
        {
            UserName = req.Email,
            Email = req.Email,
            DisplayName = req.DisplayName,
            PhoneNumber = req.Phone
        };

        var result = await _users.CreateAsync(user, req.Password);
        if (!result.Succeeded)
            throw AppException.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));

        return await IssueAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        // Use the same generic error whether the email is unknown or the password is wrong,
        // so the endpoint does not reveal which accounts exist.
        if (user is null || !await _users.CheckPasswordAsync(user, req.Password))
            throw AppException.Unauthorized("Invalid email or password.");

        return await IssueAsync(user, ct);
    }

    public async Task<AuthResponse> RefreshAsync(string rawRefreshToken, CancellationToken ct = default)
    {
        var hash = _tokens.HashRefreshToken(rawRefreshToken);
        var stored = await _db.RefreshTokens.Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null || !stored.IsActive || stored.User is null)
            throw AppException.Unauthorized("Refresh token is invalid or expired.");

        // Rotate: revoke the presented token and issue a fresh pair.
        stored.RevokedAt = DateTime.UtcNow;
        var response = await IssueAsync(stored.User, ct);
        return response;
    }

    public async Task LogoutAsync(string userId, string rawRefreshToken, CancellationToken ct = default)
    {
        var hash = _tokens.HashRefreshToken(rawRefreshToken);
        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.UserId == userId && t.TokenHash == hash, ct);
        if (stored is not null && stored.RevokedAt is null)
        {
            stored.RevokedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<UserProfileDto> GetProfileAsync(string userId, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId) ?? throw AppException.NotFound("User not found.");
        return ToDto(user);
    }

    public async Task<UserProfileDto> UpdateProfileAsync(string userId, UpdateProfileRequest req, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId) ?? throw AppException.NotFound("User not found.");
        if (req.DisplayName is not null) user.DisplayName = req.DisplayName;
        if (req.Phone is not null) user.PhoneNumber = req.Phone;
        var result = await _users.UpdateAsync(user);
        if (!result.Succeeded) throw AppException.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));
        return ToDto(user);
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordRequest req, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId) ?? throw AppException.NotFound("User not found.");
        var result = await _users.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
        if (!result.Succeeded) throw AppException.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));
        // Revoke all refresh tokens on password change.
        await _db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ForEachAsync(t => t.RevokedAt = DateTime.UtcNow, ct);
        await _db.SaveChangesAsync(ct);
    }

    private async Task<AuthResponse> IssueAsync(AppUser user, CancellationToken ct)
    {
        var issued = _tokens.Issue(user);
        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = _tokens.HashRefreshToken(issued.RefreshToken),
            ExpiresAt = issued.RefreshTokenExpiresAt,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        return new AuthResponse
        {
            AccessToken = issued.AccessToken,
            AccessTokenExpiresAt = issued.AccessTokenExpiresAt,
            RefreshToken = issued.RefreshToken,
            RefreshTokenExpiresAt = issued.RefreshTokenExpiresAt,
            User = ToDto(user)
        };
    }

    private static UserProfileDto ToDto(AppUser user) => new()
    {
        Uid = user.Id,
        Email = user.Email ?? string.Empty,
        DisplayName = user.DisplayName,
        Phone = user.PhoneNumber,
        Role = user.AdminRole is AdminRole r ? RoleWire(r) : null,
        Capabilities = user.AdminRole is AdminRole role ? AdminPrivileges.CapabilitiesFor(role) : Array.Empty<string>()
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
