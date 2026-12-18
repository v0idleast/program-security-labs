namespace StudyForge.Application.Auth;

/// <summary>Answer to a right password when the account also needs a code. It opens nothing by itself.</summary>
/// <param name="ChallengeToken">To be sent back with the code.</param>
/// <param name="ExpiresAt">Until when (UTC).</param>
public sealed record TwoFactorChallenge(string ChallengeToken, DateTimeOffset ExpiresAt);
