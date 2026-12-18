using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Second step of signing in.</summary>
/// <param name="ChallengeToken">From the answer to the password.</param>
/// <param name="Code">Six digits from the app, or a recovery code.</param>
public sealed record TwoFactorLoginRequest(
    [Required, MaxLength(2048)] string ChallengeToken,
    [Required, MaxLength(40)] string Code);
