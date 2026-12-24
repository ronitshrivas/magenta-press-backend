namespace MagentaPress.Domain.Entities;

/// <summary>
/// A single-use, time-limited password-reset ticket. Only the SHA-256 hash of the raw token is
/// stored, so a database leak does not expose working reset links. The raw token travels only in
/// the emailed link. Not tied to Identity's DataProtection token provider, so it survives app
/// redeploys (the container's DataProtection keys are not persisted).
/// </summary>
public class PasswordResetToken
{
    public long Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    /// <summary>SHA-256 hash (hex) of the raw reset token.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsUsable => UsedAt is null && DateTime.UtcNow < ExpiresAt;
}

/// <summary>
/// A one-time passcode (OTP) sent to a user's email for a given purpose (login, email
/// verification, etc.). Only the hash of the code is stored. A code is consumed on successful
/// verification and locked out after too many failed attempts.
/// </summary>
public class OtpCode
{
    public long Id { get; set; }

    /// <summary>Normalized (lower-cased) email the code was issued to.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>What the code authorizes: "login" | "email_verification" | "password_reset".</summary>
    public string Purpose { get; set; } = string.Empty;

    /// <summary>SHA-256 hash (hex) of the numeric code.</summary>
    public string CodeHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsUsable => ConsumedAt is null && DateTime.UtcNow < ExpiresAt;
}
