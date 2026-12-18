namespace StudyForge.Application.Admin;

/// <summary>An account as administrators see it: who it is and how much AI it uses, nothing about what it studies.</summary>
/// <param name="Id">Account id.</param>
/// <param name="Email">Email.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="Role">Role.</param>
/// <param name="IsBlocked">Whether the account is blocked.</param>
/// <param name="IsSelf">Whether this is the administrator who is looking.</param>
/// <param name="DailyAiQuota">Own daily limit of AI cards; <c>null</c> = the default.</param>
/// <param name="EffectiveAiQuota">The limit in force.</param>
/// <param name="AiCardsToday">AI cards made today (UTC).</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="TwoFactorEnabled">Whether sign-in needs a code besides the password.</param>
public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool IsBlocked,
    bool IsSelf,
    int? DailyAiQuota,
    int EffectiveAiQuota,
    int AiCardsToday,
    DateTimeOffset CreatedAt,
    bool TwoFactorEnabled);
