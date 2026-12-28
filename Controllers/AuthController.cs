using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MagentaPress.Dtos.Auth;
using MagentaPress.Infrastructure.Auth;
using MagentaPress.Services;

namespace MagentaPress.Controllers;

/// <summary>Authentication and account endpoints: register, login, refresh, logout, profile.</summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IOtpService _otp;
    private readonly ICurrentUser _current;

    public AuthController(IAuthService auth, IOtpService otp, ICurrentUser current)
    {
        _auth = auth;
        _otp = otp;
        _current = current;
    }

    /// <summary>Create a new customer account and return tokens.</summary>
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest req, CancellationToken ct)
        => Ok(await _auth.RegisterAsync(req, ct));

    /// <summary>Authenticate with email + password.</summary>
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
        => Ok(await _auth.LoginAsync(req, ct));

    /// <summary>Sign in (or sign up) with a Google ID token obtained client-side. Verifies the token
    /// with Google, links/creates the account by email, and returns the usual token pair.</summary>
    [HttpPost("google")]
    public async Task<ActionResult<AuthResponse>> Google(GoogleSignInRequest req, CancellationToken ct)
        => Ok(await _auth.GoogleSignInAsync(req.IdToken, ct));

    /// <summary>Request a password-reset email. Always returns 200 (never reveals whether the
    /// email is registered).</summary>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest req, CancellationToken ct)
    {
        await _auth.ForgotPasswordAsync(req.Email, ct);
        return Ok(new { message = "If an account exists for that email, a reset link has been sent." });
    }

    /// <summary>Complete a password reset using the token from the emailed link.</summary>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest req, CancellationToken ct)
    {
        await _auth.ResetPasswordAsync(req.Token, req.NewPassword, ct);
        return Ok(new { message = "Your password has been reset. Please sign in with your new password." });
    }

    /// <summary>Send a one-time passcode to the given email for the given purpose.</summary>
    [HttpPost("request-otp")]
    public async Task<IActionResult> RequestOtp(RequestOtpRequest req, CancellationToken ct)
    {
        await _otp.RequestAsync(req.Email, req.Purpose, ct);
        return Ok(new { message = "If an account exists for that email, a code has been sent." });
    }

    /// <summary>Verify a one-time passcode.</summary>
    [HttpPost("verify-otp")]
    public async Task<ActionResult<OtpVerifiedResponse>> VerifyOtp(VerifyOtpRequest req, CancellationToken ct)
    {
        var ok = await _otp.VerifyAsync(req.Email, req.Purpose, req.Code, ct);
        return Ok(new OtpVerifiedResponse { Verified = ok, Purpose = req.Purpose });
    }

    /// <summary>Exchange a valid refresh token for a fresh token pair (rotating refresh tokens).</summary>
    [HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest req, CancellationToken ct)
        => Ok(await _auth.RefreshAsync(req.RefreshToken, ct));

    /// <summary>Revoke the supplied refresh token for the current user.</summary>
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest req, CancellationToken ct)
    {
        await _auth.LogoutAsync(_current.UserId, req.RefreshToken, ct);
        return NoContent();
    }

    /// <summary>Return the authenticated user's profile.</summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
        => Ok(await _auth.GetProfileAsync(_current.UserId, ct));

    /// <summary>Update display name / phone on the current account.</summary>
    [Authorize]
    [HttpPatch("me")]
    public async Task<ActionResult<UserProfileDto>> UpdateMe(UpdateProfileRequest req, CancellationToken ct)
        => Ok(await _auth.UpdateProfileAsync(_current.UserId, req, ct));

    /// <summary>Change the current user's password (revokes existing refresh tokens).</summary>
    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req, CancellationToken ct)
    {
        await _auth.ChangePasswordAsync(_current.UserId, req, ct);
        return NoContent();
    }
}
