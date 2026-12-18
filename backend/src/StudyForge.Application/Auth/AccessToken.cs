namespace StudyForge.Application.Auth;

/// <summary>A signed, short-lived bearer token.</summary>
/// <param name="Token">Encoded token sent in the <c>Authorization</c> header.</param>
/// <param name="ExpiresAt">Expiry time (UTC).</param>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
