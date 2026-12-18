namespace StudyForge.Infrastructure.Identity;

/// <summary>
/// Initial administrator, configured under <c>SeedAdmin:*</c> (environment variables or user secrets,
/// never committed). Seeding is skipped while email or password is empty.
/// </summary>
public sealed class AdminSeedOptions
{
    public const string SectionName = "SeedAdmin";

    public string? Email { get; set; }

    public string? Password { get; set; }

    public string DisplayName { get; set; } = "Administrator";
}
