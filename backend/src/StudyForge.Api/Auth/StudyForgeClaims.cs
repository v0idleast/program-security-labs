namespace StudyForge.Api.Auth;

/// <summary>Claim names carried by StudyForge access tokens (short JWT names, no inbound mapping).</summary>
public static class StudyForgeClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";

    /// <summary>Session stamp of the account when the token was issued.</summary>
    public const string SessionStamp = "sst";

    /// <summary>Present (value <c>1</c>) when the person signed in with two factors.</summary>
    public const string SecondFactor = "2fa";
}
