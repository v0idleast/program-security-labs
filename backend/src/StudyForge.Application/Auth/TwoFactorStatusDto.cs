namespace StudyForge.Application.Auth;

/// <summary>State of the caller's second factor.</summary>
/// <param name="IsEnabled">Whether sign-in asks for a code.</param>
/// <param name="EnabledAt">Since when (UTC).</param>
/// <param name="RecoveryCodesLeft">Recovery codes that were not used yet.</param>
/// <param name="IsRequired">Whether this account may not turn it off.</param>
public sealed record TwoFactorStatusDto(bool IsEnabled, DateTimeOffset? EnabledAt, int RecoveryCodesLeft, bool IsRequired);
