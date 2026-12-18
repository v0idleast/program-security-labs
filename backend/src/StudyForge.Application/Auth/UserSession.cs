namespace StudyForge.Application.Auth;

/// <summary>What has to hold for the access tokens of an account to be accepted.</summary>
/// <param name="SessionStamp">Stamp the token must carry.</param>
/// <param name="Role">Role the token must carry.</param>
/// <param name="IsBlocked">Whether the account is blocked, so that no token is accepted.</param>
public sealed record UserSession(string SessionStamp, string Role, bool IsBlocked);
