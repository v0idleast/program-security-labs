using Microsoft.AspNetCore.Identity;

namespace StudyForge.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity user (the <c>User</c> entity of the domain model). Identity stores the
/// email, the salted password hash (PBKDF2) and lockout data; StudyForge adds its own profile fields.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public const int DisplayNameMaxLength = 50;

    /// <summary>Name shown in the UI.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Blocked accounts cannot sign in or refresh their session.</summary>
    public bool IsBlocked { get; set; }

    /// <summary>AI cards per day; <c>null</c> means the configured default.</summary>
    public int? DailyAiQuota { get; set; }

    /// <summary>Registration time (UTC).</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
