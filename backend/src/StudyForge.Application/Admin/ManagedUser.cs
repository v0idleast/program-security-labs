namespace StudyForge.Application.Admin;

/// <summary>An account as stored, for administration.</summary>
/// <param name="Id">Account id.</param>
/// <param name="Email">Email.</param>
/// <param name="DisplayName">Name.</param>
/// <param name="Role">Role (see <see cref="Domain.Users.UserRoles"/>).</param>
/// <param name="IsBlocked">Whether the account is blocked.</param>
/// <param name="DailyAiQuota">Own daily limit of AI cards; <c>null</c> = the server's default.</param>
/// <param name="CreatedAt">When it was created (UTC).</param>
/// <param name="TwoFactorEnabled">Whether sign-in needs a code besides the password.</param>
public sealed record ManagedUser(
    Guid Id, string Email, string DisplayName, string Role, bool IsBlocked, int? DailyAiQuota, DateTimeOffset CreatedAt, bool TwoFactorEnabled);
