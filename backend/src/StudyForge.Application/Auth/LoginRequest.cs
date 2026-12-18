using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Email/password sign-in.</summary>
/// <param name="Email">Login email.</param>
/// <param name="Password">Account password.</param>
public sealed record LoginRequest(
    [Required, MaxLength(254)] string Email,
    [Required, MaxLength(128)] string Password);
