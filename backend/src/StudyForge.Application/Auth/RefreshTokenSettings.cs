namespace StudyForge.Application.Auth;

/// <summary>Refresh-token policy, bound from configuration (<c>Jwt:RefreshTokenDays</c>).</summary>
/// <param name="Lifetime">How long a refresh token stays valid after it is issued.</param>
public sealed record RefreshTokenSettings(TimeSpan Lifetime);
