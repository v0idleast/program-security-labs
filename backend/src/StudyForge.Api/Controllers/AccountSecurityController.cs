using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudyForge.Api.Auth;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Controllers;

/// <summary>The signed-in user's password and second factor. Every change asks for the password again and ends all other sessions.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class AccountSecurityController(AccountSecurityService security) : ControllerBase
{
    /// <summary>Changes the password.</summary>
    /// <response code="200">Changed; this is the new session, all others have ended.</response>
    /// <response code="400">The present password is wrong, or the new one is not allowed.</response>
    [HttpPost("password")]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<AuthResponse> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        RefreshTokenCookie.StartSession(Response, await security.ChangePasswordAsync(request, cancellationToken));

    /// <summary>Tells whether two-factor sign-in is on and how many recovery codes are left.</summary>
    [HttpGet("two-factor")]
    [ProducesResponseType<TwoFactorStatusDto>(StatusCodes.Status200OK)]
    public Task<TwoFactorStatusDto> Status(CancellationToken cancellationToken) => security.GetStatusAsync(cancellationToken);

    /// <summary>Makes a secret for the authenticator app. Sign-in does not change until it is confirmed with a code.</summary>
    /// <response code="400">The password is wrong.</response>
    /// <response code="409">Two-factor sign-in is already on.</response>
    [HttpPost("two-factor/setup")]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<TwoFactorSetupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<TwoFactorSetupDto> Setup(ConfirmPasswordRequest request, CancellationToken cancellationToken) =>
        security.BeginSetupAsync(request, cancellationToken);

    /// <summary>Turns two-factor sign-in on with the first code from the app.</summary>
    /// <response code="400">The code is wrong.</response>
    /// <response code="409">The set-up was not started, or it is already on.</response>
    [HttpPost("two-factor/enable")]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<TwoFactorEnabledResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<TwoFactorEnabledResponse> Enable(EnableTwoFactorRequest request, CancellationToken cancellationToken)
    {
        var enabled = await security.EnableAsync(request, cancellationToken);
        return new TwoFactorEnabledResponse(RefreshTokenCookie.StartSession(Response, enabled.Session), enabled.RecoveryCodes);
    }

    /// <summary>Turns two-factor sign-in off. Needs the password and a code; administrators cannot do it.</summary>
    /// <response code="400">The password or the code is wrong.</response>
    /// <response code="409">It is not on, or this account needs it.</response>
    [HttpPost("two-factor/disable")]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<AuthResponse> Disable(ConfirmTwoFactorRequest request, CancellationToken cancellationToken) =>
        RefreshTokenCookie.StartSession(Response, await security.DisableAsync(request, cancellationToken));

    /// <summary>Replaces the recovery codes. Needs the password and a code.</summary>
    /// <response code="400">The password or the code is wrong.</response>
    /// <response code="409">Two-factor sign-in is not on.</response>
    [HttpPost("two-factor/recovery-codes")]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<RecoveryCodesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<RecoveryCodesResponse> RenewRecoveryCodes(ConfirmTwoFactorRequest request, CancellationToken cancellationToken) =>
        new(await security.RenewRecoveryCodesAsync(request, cancellationToken));
}
