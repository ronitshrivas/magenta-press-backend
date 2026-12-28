using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;
using MagentaPress.Dtos.Auth;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Infrastructure.Email;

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
    Task ForgotPasswordAsync(string email, CancellationToken ct = default);
    Task ResetPasswordAsync(string rawToken, string newPassword, CancellationToken ct = default);
    Task<AuthResponse> GoogleSignInAsync(string idToken, CancellationToken ct = default);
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
    private readonly IEmailSender _email;
    private readonly AuthEmailOptions _authOpt;
    private readonly ILogger<AuthService> _log;

    private readonly GoogleAuthOptions _googleOpt;

    public AuthService(UserManager<AppUser> users, ITokenService tokens, AppDbContext db,
        IEmailSender email, IOptions<AuthEmailOptions> authOpt, IOptions<GoogleAuthOptions> googleOpt, ILogger<AuthService> log)
    {
        _users = users;
        _tokens = tokens;
        _db = db;
        _email = email;
        _authOpt = authOpt.Value;
        _googleOpt = googleOpt.Value;
        _log = log;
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

        // Send a welcome email (best-effort; never fails the signup if email is down).
        if (_authOpt.SendWelcomeEmail)
            await SafeSendWelcomeAsync(user, ct);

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
        await SafeSendPasswordChangedAsync(user, ct);
    }

    public async Task ForgotPasswordAsync(string email, CancellationToken ct = default)
    {
        var user = await _users.FindByEmailAsync(email);
        // Always behave the same whether or not the account exists (no account enumeration).
        if (user is null)
        {
            _log.LogInformation("Forgot-password requested for unknown email (no action).");
            return;
        }

        // Invalidate any outstanding reset tokens for this user, then issue a fresh one.
        var outstanding = await _db.PasswordResetTokens
            .Where(t => t.UserId == user.Id && t.UsedAt == null)
            .ToListAsync(ct);
        foreach (var t in outstanding) t.UsedAt = DateTime.UtcNow;

        var rawToken = GenerateUrlToken();
        _db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = Sha256Hex(rawToken),
            ExpiresAt = DateTime.UtcNow.AddMinutes(_authOpt.ResetTokenExpiryMinutes)
        });
        await _db.SaveChangesAsync(ct);

        var url = $"{_authOpt.FrontendBaseUrl.TrimEnd('/')}{_authOpt.ResetPasswordPath}?token={rawToken}";
        var (subject, html) = EmailTemplates.PasswordReset(user.DisplayName, url, _authOpt.ResetTokenExpiryMinutes);
        await _email.SendAsync(user.Email!, subject, html, ct);
        _log.LogInformation("Password-reset email sent to user {UserId}", user.Id);
    }

    public async Task ResetPasswordAsync(string rawToken, string newPassword, CancellationToken ct = default)
    {
        var hash = Sha256Hex(rawToken);
        var token = await _db.PasswordResetTokens.Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token is null || !token.IsUsable || token.User is null)
            throw AppException.Validation("This password-reset link is invalid or has expired.");

        // Set the new password without needing Identity's DataProtection token provider (its keys
        // are not persisted across redeploys). Our own PasswordResetToken already authorized this.
        // Validate the new password against the configured rules first, then swap it in.
        foreach (var validator in _users.PasswordValidators)
        {
            var check = await validator.ValidateAsync(_users, token.User, newPassword);
            if (!check.Succeeded)
                throw AppException.Validation(string.Join("; ", check.Errors.Select(e => e.Description)));
        }
        await _users.RemovePasswordAsync(token.User);
        var result = await _users.AddPasswordAsync(token.User, newPassword);
        if (!result.Succeeded)
            throw AppException.Validation(string.Join("; ", result.Errors.Select(e => e.Description)));

        token.UsedAt = DateTime.UtcNow;

        // Revoke all refresh tokens so existing sessions are logged out after a reset.
        await _db.RefreshTokens.Where(t => t.UserId == token.UserId && t.RevokedAt == null)
            .ForEachAsync(t => t.RevokedAt = DateTime.UtcNow, ct);
        await _db.SaveChangesAsync(ct);
        _log.LogInformation("Password reset completed for user {UserId}", token.UserId);
        await SafeSendPasswordChangedAsync(token.User, ct);
    }

    private async Task SafeSendPasswordChangedAsync(AppUser user, CancellationToken ct)
    {
        try
        {
            var (subject, html) = EmailTemplates.PasswordChanged(
                user.DisplayName, "your device", DateTime.UtcNow.ToString("d MMM yyyy HH:mm 'UTC'"));
            await _email.SendAsync(user.Email!, subject, html, ct);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Password-changed email failed for {UserId} (non-fatal).", user.Id);
        }
    }

    private async Task SafeSendWelcomeAsync(AppUser user, CancellationToken ct)
    {
        try
        {
            var (subject, html) = EmailTemplates.Welcome(user.DisplayName);
            await _email.SendAsync(user.Email!, subject, html, ct);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Welcome email failed for {UserId} (non-fatal).", user.Id);
        }
    }

    private static string GenerateUrlToken()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static string Sha256Hex(string value)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

        public async Task<AuthResponse> GoogleSignInAsync(string idToken, CancellationToken ct = default)
    {
        if (_googleOpt.ClientIds.Count == 0)
            throw AppException.Validation("Google Sign-In is not configured.");

        // Verify the ID token with Google: checks signature against Google's public keys, expiry,
        // issuer, and that the audience is one of our configured client IDs.
        Google.Apis.Auth.GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await Google.Apis.Auth.GoogleJsonWebSignature.ValidateAsync(idToken,
                new Google.Apis.Auth.GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = _googleOpt.ClientIds
                });
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Google token validation failed.");
            throw AppException.Unauthorized("Invalid Google sign-in token.");
        }

        if (string.IsNullOrWhiteSpace(payload.Email))
            throw AppException.Unauthorized("Google account has no email.");
        if (_googleOpt.RequireVerifiedEmail && payload.EmailVerified != true)
            throw AppException.Unauthorized("Your Google email is not verified.");

        var email = payload.Email.Trim();
        var user = await _users.FindByEmailAsync(email);

        if (user is null)
        {
            // New Google user: create a passwordless account linked to the Google identity.
            user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = string.IsNullOrWhiteSpace(payload.Name) ? email : payload.Name,
                GoogleId = payload.Subject
            };
            var created = await _users.CreateAsync(user);
            if (!created.Succeeded)
                throw AppException.Validation(string.Join("; ", created.Errors.Select(e => e.Description)));

            // Welcome email (best-effort) for brand-new accounts.
            try
            {
                var (subject, html) = EmailTemplates.Welcome(user.DisplayName);
                await _email.SendAsync(user.Email!, subject, html, ct);
            }
            catch (Exception ex) { _log.LogWarning(ex, "Welcome email failed for Google sign-up {UserId}.", user.Id); }
        }
        else
        {
            // Existing account (possibly password-based): link it to this Google identity.
            if (string.IsNullOrEmpty(user.GoogleId))
            {
                user.GoogleId = payload.Subject;
                user.EmailConfirmed = true;
                if (string.IsNullOrWhiteSpace(user.DisplayName) && !string.IsNullOrWhiteSpace(payload.Name))
                    user.DisplayName = payload.Name;
                await _users.UpdateAsync(user);
            }
        }

        _log.LogInformation("Google sign-in for user {UserId}", user.Id);
        return await IssueAsync(user, ct);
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
