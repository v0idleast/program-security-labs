using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Asks for both factors before the second one is changed.</summary>
/// <param name="Password">Present password.</param>
/// <param name="Code">Six digits from the app, or a recovery code.</param>
public sealed record ConfirmTwoFactorRequest(
    [Required, MaxLength(128)] string Password,
    [Required, MaxLength(40)] string Code);
