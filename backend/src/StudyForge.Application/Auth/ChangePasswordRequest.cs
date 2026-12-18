using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Changes the caller's password.</summary>
/// <param name="CurrentPassword">Present password.</param>
/// <param name="NewPassword">8–128 characters with at least one letter and one digit.</param>
public sealed record ChangePasswordRequest(
    [Required, MaxLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8),
        RegularExpression(@"^(?=.*\p{L})(?=.*\d).*$", ErrorMessage = "Password must contain at least one letter and one digit.")]
    string NewPassword);
