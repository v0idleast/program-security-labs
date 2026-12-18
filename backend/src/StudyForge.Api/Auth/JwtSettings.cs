namespace StudyForge.Api.Auth;

/// <summary>
/// Access/refresh token settings, bound from the <c>Jwt</c> section. <see cref="SigningKey"/> is a
/// secret: supply it via the <c>Jwt__SigningKey</c> environment variable or user secrets, never a
/// committed file. In Development a random key is generated per run when none is configured.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum signing-key length for HMAC-SHA256 (256 bits).</summary>
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "StudyForge";

    public string Audience { get; set; } = "StudyForge";

    public string? SigningKey { get; set; }

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;
}
