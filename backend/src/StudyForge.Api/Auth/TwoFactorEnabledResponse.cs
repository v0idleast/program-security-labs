namespace StudyForge.Api.Auth;

/// <summary>Two-factor sign-in is on: a new session, and the recovery codes, which are shown only now.</summary>
/// <param name="Session">New session; all others have ended.</param>
/// <param name="RecoveryCodes">Ten codes, each works once.</param>
public sealed record TwoFactorEnabledResponse(AuthResponse Session, IReadOnlyList<string> RecoveryCodes);
