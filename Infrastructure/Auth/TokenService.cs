using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MagentaPress.Domain.Entities;
using MagentaPress.Domain.Enums;

namespace MagentaPress.Infrastructure.Auth;

public record IssuedTokens(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt);

public interface ITokenService
{
    IssuedTokens Issue(AppUser user);
    string HashRefreshToken(string rawToken);
}

/// <summary>Issues signed JWT access tokens and opaque refresh tokens.</summary>
public class TokenService : ITokenService
{
    private readonly JwtOptions _options;

    public TokenService(IOptions<JwtOptions> options) => _options = options.Value;

    public IssuedTokens Issue(AppUser user)
    {
        var now = DateTime.UtcNow;
        var accessExpires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new("name", user.DisplayName)
        };

        if (user.AdminRole is AdminRole role)
        {
            // Store the role in both a readable claim and the standard Role claim.
            claims.Add(new Claim(CustomClaims.AdminRole, RoleWire(role)));
            claims.Add(new Claim(ClaimTypes.Role, RoleWire(role)));
            foreach (var cap in AdminPrivileges.CapabilitiesFor(role))
                claims.Add(new Claim(CustomClaims.Capability, cap));

            // Which storefront this admin manages. An unscoped SuperAdmin (no AdminStore) manages both.
            var storeWire = user.AdminStore switch
            {
                Store.MagentaPress => "magenta_press",
                Store.Estore => "estore",
                _ => role == AdminRole.SuperAdmin ? "both" : "magenta_press" // default legacy admins to Magenta Press
            };
            claims.Add(new Claim(CustomClaims.AdminStore, storeWire));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: accessExpires,
            signingCredentials: creds);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

        // Opaque, high-entropy refresh token. Only its hash is persisted.
        var rawRefresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var refreshExpires = now.AddDays(_options.RefreshTokenDays);

        return new IssuedTokens(accessToken, accessExpires, rawRefresh, refreshExpires);
    }

    public string HashRefreshToken(string rawToken)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    // The wire value for an AdminRole (e.g. SuperAdmin -> "super_admin").
    private static string RoleWire(AdminRole role) => role switch
    {
        AdminRole.SuperAdmin     => "super_admin",
        AdminRole.Admin          => "admin",
        AdminRole.ProductManager => "product_manager",
        AdminRole.OrderManager   => "order_manager",
        AdminRole.ContentManager => "content_manager",
        _ => "admin"
    };
}
