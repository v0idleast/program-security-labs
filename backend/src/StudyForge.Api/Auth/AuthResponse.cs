using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>Body of a successful register, login or refresh. The refresh token is only in the cookie.</summary>
/// <param name="User">The signed-in user.</param>
/// <param name="AccessToken">Bearer token for the <c>Authorization</c> header.</param>
/// <param name="AccessTokenExpiresAt">Expiry of the access token (UTC).</param>
public sealed record AuthResponse(UserDto User, string AccessToken, DateTimeOffset AccessTokenExpiresAt);
