using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Asks for the password again before a sensitive change.</summary>
/// <param name="Password">Present password.</param>
public sealed record ConfirmPasswordRequest([Required, MaxLength(128)] string Password);
