namespace StudyForge.Application.Auth;

/// <summary>Result of turning two-factor sign-in on.</summary>
/// <param name="Session">New session of the caller; all others have ended.</param>
/// <param name="RecoveryCodes">Recovery codes in clear, shown only now.</param>
public sealed record TwoFactorEnabled(AuthResult Session, IReadOnlyList<string> RecoveryCodes);
