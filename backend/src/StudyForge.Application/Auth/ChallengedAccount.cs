namespace StudyForge.Application.Auth;

/// <summary>Content of a valid challenge.</summary>
/// <param name="UserId">Account whose password was right.</param>
/// <param name="SessionStamp">Stamp of the account at that moment; a later change makes the challenge useless.</param>
public sealed record ChallengedAccount(Guid UserId, string SessionStamp);
