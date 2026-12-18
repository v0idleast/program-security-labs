namespace StudyForge.Application.Auth;

/// <summary>Result of a right password: a session, or a challenge when a code is still needed. Exactly one is set.</summary>
/// <param name="Session">The new session.</param>
/// <param name="Challenge">What to send back with the code.</param>
public sealed record LoginResult(AuthResult? Session, TwoFactorChallenge? Challenge);
