using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MagentaPress.Data;
using MagentaPress.Domain.Entities;
using MagentaPress.Infrastructure;
using MagentaPress.Infrastructure.Email;

namespace MagentaPress.Services;

public interface IOtpService
{
    /// <summary>Generate and email a one-time passcode for the given email + purpose. Rate-limited.
    /// Returns silently whether or not the email maps to an account (no enumeration).</summary>
    Task RequestAsync(string email, string purpose, CancellationToken ct = default);

    /// <summary>Verify a submitted code. Throws on invalid/expired/too-many-attempts. Consumes the
    /// code on success.</summary>
    Task<bool> VerifyAsync(string email, string purpose, string code, CancellationToken ct = default);
}

/// <summary>
/// Email one-time passcodes (OTP). Codes are 6-digit numeric, hashed in the DB, single-use,
/// time-limited, attempt-limited, and rate-limited per email+purpose. Independent of Identity's
/// DataProtection token provider so it survives redeploys.
/// </summary>
public class OtpService : IOtpService
{
    private readonly AppDbContext _db;
    private readonly IEmailSender _email;
    private readonly UserManager<AppUser> _users;
    private readonly AuthEmailOptions _opt;
    private readonly ILogger<OtpService> _log;

    public OtpService(AppDbContext db, IEmailSender email, UserManager<AppUser> users,
        IOptions<AuthEmailOptions> opt, ILogger<OtpService> log)
    { _db = db; _email = email; _users = users; _opt = opt.Value; _log = log; }

    public async Task RequestAsync(string email, string purpose, CancellationToken ct = default)
    {
        var normalized = Normalize(email);
        purpose = NormalizePurpose(purpose);

        // Rate-limit: refuse a new code if one was issued very recently for this email+purpose.
        var recentCutoff = DateTime.UtcNow.AddSeconds(-_opt.OtpResendCooldownSeconds);
        var tooSoon = await _db.OtpCodes.AsNoTracking()
            .AnyAsync(o => o.Email == normalized && o.Purpose == purpose && o.CreatedAt > recentCutoff, ct);
        if (tooSoon)
            throw AppException.Conflict("OTP_RATE_LIMITED", "A code was just sent. Please wait a moment before requesting another.");

        // Invalidate any still-active codes for this email+purpose (only the newest should work).
        var active = await _db.OtpCodes
            .Where(o => o.Email == normalized && o.Purpose == purpose && o.ConsumedAt == null)
            .ToListAsync(ct);
        foreach (var old in active) old.ConsumedAt = DateTime.UtcNow;

        var code = GenerateNumericCode(6);
        _db.OtpCodes.Add(new OtpCode
        {
            Email = normalized,
            Purpose = purpose,
            CodeHash = Hash(code),
            ExpiresAt = DateTime.UtcNow.AddMinutes(_opt.OtpExpiryMinutes)
        });
        await _db.SaveChangesAsync(ct);

        // Resolve a display name if the email maps to an account (for a friendlier email).
        var user = await _users.FindByEmailAsync(normalized);
        var (subject, html) = EmailTemplates.Otp(user?.DisplayName ?? "", code, _opt.OtpExpiryMinutes, purpose);
        await _email.SendAsync(normalized, subject, html, ct);
        _log.LogInformation("OTP issued for {Email} ({Purpose})", normalized, purpose);
    }

    public async Task<bool> VerifyAsync(string email, string purpose, string code, CancellationToken ct = default)
    {
        var normalized = Normalize(email);
        purpose = NormalizePurpose(purpose);

        var otp = await _db.OtpCodes
            .Where(o => o.Email == normalized && o.Purpose == purpose && o.ConsumedAt == null)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (otp is null || !otp.IsUsable)
            throw AppException.Validation("The code is invalid or has expired. Please request a new one.");

        if (otp.Attempts >= _opt.OtpMaxAttempts)
        {
            otp.ConsumedAt = DateTime.UtcNow; // lock it out
            await _db.SaveChangesAsync(ct);
            throw AppException.Conflict("OTP_TOO_MANY_ATTEMPTS", "Too many incorrect attempts. Please request a new code.");
        }

        if (!FixedTimeEquals(otp.CodeHash, Hash(code)))
        {
            otp.Attempts += 1;
            await _db.SaveChangesAsync(ct);
            throw AppException.Validation("The code is incorrect.");
        }

        otp.ConsumedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // -------- helpers --------
    private static string Normalize(string email) => (email ?? "").Trim().ToLowerInvariant();

    private static string NormalizePurpose(string purpose)
    {
        var p = (purpose ?? "").Trim().ToLowerInvariant();
        return p is "login" or "email_verification" or "password_reset" ? p : "email_verification";
    }

    private static string GenerateNumericCode(int digits)
    {
        // Uniform 0..10^digits-1, left-padded.
        var max = (int)Math.Pow(10, digits);
        var n = RandomNumberGenerator.GetInt32(0, max);
        return n.ToString().PadLeft(digits, '0');
    }

    private static string Hash(string value)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string a, string b)
        => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}
