using System.ComponentModel.DataAnnotations;

namespace StudyForge.Application.Auth;

/// <summary>Finishes the set-up.</summary>
/// <param name="Code">Six digits from the app.</param>
public sealed record EnableTwoFactorRequest([Required, MaxLength(40)] string Code);
