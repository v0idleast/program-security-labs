using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Self-registration of a new student account.</summary>
/// <param name="Email">Login email (unique, case-insensitive).</param>
/// <param name="Password">8–128 characters with at least one letter and one digit.</param>
/// <param name="DisplayName">Name shown in the UI and on group leaderboards.</param>
public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8),
        RegularExpression(@"^(?=.*\p{L})(?=.*\d).*$", ErrorMessage = "Password must contain at least one letter and one digit.")]
    string Password,
    [Required, StringLength(50, MinimumLength = 2)] string DisplayName);
