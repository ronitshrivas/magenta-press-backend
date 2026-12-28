using System.ComponentModel.DataAnnotations;

namespace MagentaPress.Dtos.Auth;

public class RegisterRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(128)]
    public string Password { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? Phone { get; set; }
}

public class LoginRequest
{
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
}

public class RefreshRequest
{
    [Required] public string RefreshToken { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required] public string CurrentPassword { get; set; } = string.Empty;
    [Required, MinLength(8), MaxLength(128)] public string NewPassword { get; set; } = string.Empty;
}

/// <summary>What the client receives after a successful login/register/refresh.</summary>
public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime RefreshTokenExpiresAt { get; set; }
    public UserProfileDto User { get; set; } = new();
}

public class UserProfileDto
{
    public string Uid { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Role { get; set; }
    public IReadOnlyCollection<string> Capabilities { get; set; } = Array.Empty<string>();
}

public class UpdateProfileRequest
{
    [MaxLength(120)] public string? DisplayName { get; set; }
    [MaxLength(30)]  public string? Phone { get; set; }
}

// ---------- Password reset ----------
public class ForgotPasswordRequest
{
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    [Required] public string Token { get; set; } = string.Empty;
    [Required, MinLength(8), MaxLength(128)] public string NewPassword { get; set; } = string.Empty;
}

// ---------- OTP ----------
public class RequestOtpRequest
{
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;

    /// <summary>"login" | "email_verification" | "password_reset". Defaults to email_verification.</summary>
    [MaxLength(40)] public string Purpose { get; set; } = "email_verification";
}

public class VerifyOtpRequest
{
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string Purpose { get; set; } = "email_verification";
    [Required, RegularExpression("^[0-9]{6}$", ErrorMessage = "The code must be 6 digits.")]
    public string Code { get; set; } = string.Empty;
}

public class OtpVerifiedResponse
{
    public bool Verified { get; set; }
    public string Purpose { get; set; } = string.Empty;
}


// ---------- Google Sign-In ----------
public class GoogleSignInRequest
{
    /// <summary>The Google ID token (JWT) obtained client-side from Google Identity Services.</summary>
    [Required] public string IdToken { get; set; } = string.Empty;
}
