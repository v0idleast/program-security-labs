namespace StudyForge.Application.Auth;

/// <summary>Settings of two-factor sign-in (section <c>TwoFactor</c>).</summary>
public sealed class TwoFactorSettings
{
    /// <summary>Name of the configuration section.</summary>
    public const string SectionName = "TwoFactor";

    /// <summary>Whether the administration opens only for administrators who signed in with a second factor.</summary>
    public bool RequiredForAdmins { get; set; } = true;
}
