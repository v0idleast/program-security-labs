namespace StudyForge.Application.Auth;

/// <summary>Tokens and profile produced by a successful register, login or refresh.</summary>
/// <param name="User">The signed-in user.</param>
/// <param name="AccessToken">Short-lived bearer token.</param>
/// <param name="RefreshToken">Secret refresh-token value (the API puts it in an HTTP-only cookie).</param>
/// <param name="RefreshTokenExpiresAt">Expiry of <paramref name="RefreshToken"/> (UTC).</param>
public sealed record AuthResult(UserDto User, AccessToken AccessToken, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
