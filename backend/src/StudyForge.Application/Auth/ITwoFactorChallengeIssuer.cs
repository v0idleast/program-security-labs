namespace StudyForge.Application.Auth;

/// <summary>Makes and reads the proof that the password was right, which is needed to send the code.</summary>
public interface ITwoFactorChallengeIssuer
{
    /// <summary>Issues a challenge for an account whose password was right.</summary>
    TwoFactorChallenge Issue(UserAccount account);

    /// <summary>Reads a challenge; <c>null</c> when it is forged, expired or something else.</summary>
    Task<ChallengedAccount?> ReadAsync(string token);
}
