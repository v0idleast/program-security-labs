using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StudyForge.Api.Auth;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Controllers;

/// <summary>Registration, sign-in, session refresh and the current user's profile.</summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(AuthService authService, ICurrentUser currentUser) : ControllerBase
{
    /// <summary>Creates a student account and signs it in.</summary>
    /// <response code="201">Account created; the refresh token is set as an HTTP-only cookie.</response>
    /// <response code="400">Invalid input (email format, password policy, display name).</response>
    /// <response code="409">The email is already registered.</response>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Me), SignIn(result));
    }

    /// <summary>Signs in with email and password.</summary>
    /// <response code="200">Signed in; the refresh token is set as an HTTP-only cookie.</response>
    /// <response code="202">The password is right, but the account has a second factor: send the code to <c>login/two-factor</c>.</response>
    /// <response code="401">Wrong email or password, or the account is temporarily locked.</response>
    /// <response code="403">The account is blocked.</response>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<TwoFactorChallenge>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return result.Session is { } session ? SignIn(session) : StatusCode(StatusCodes.Status202Accepted, result.Challenge);
    }

    /// <summary>Second step of signing in: the code from the authenticator app, or a recovery code.</summary>
    /// <response code="200">Signed in; the refresh token is set as an HTTP-only cookie.</response>
    /// <response code="401">Wrong or used code, too much time since the password, or the account is temporarily locked.</response>
    /// <response code="403">The account is blocked.</response>
    [HttpPost("login/two-factor")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationSetup.CredentialsRateLimitPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AuthResponse>> LoginWithCode(TwoFactorLoginRequest request, CancellationToken cancellationToken) =>
        SignIn(await authService.LoginWithCodeAsync(request, cancellationToken));

    /// <summary>Issues a new access token using the refresh-token cookie, and rotates the cookie.</summary>
    /// <response code="200">Session refreshed.</response>
    /// <response code="401">The cookie is missing, expired or revoked.</response>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken cancellationToken) =>
        // On failure the cookie is left alone: a parallel request may already have replaced it with a valid one.
        SignIn(await authService.RefreshAsync(RefreshTokenCookie.Read(Request), cancellationToken));

    /// <summary>Signs out: revokes the refresh token and clears the cookie.</summary>
    /// <response code="204">Signed out (also when there was no session).</response>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>Returns the profile of the signed-in user.</summary>
    /// <response code="200">The current user.</response>
    /// <response code="401">No valid access token.</response>
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken cancellationToken) =>
        await authService.GetProfileAsync(currentUser.UserId, cancellationToken);

    private AuthResponse SignIn(AuthResult result) => RefreshTokenCookie.StartSession(Response, result);
}
