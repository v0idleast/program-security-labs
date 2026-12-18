namespace StudyForge.Application.Auth;

/// <summary>Identity-store view of a user, without any credential data.</summary>
/// <param name="Id">User id.</param>
/// <param name="Email">Login email.</param>
/// <param name="DisplayName">Name shown in the UI.</param>
/// <param name="Role">Single role, see <see cref="Domain.Users.UserRoles"/>.</param>
/// <param name="IsBlocked">Whether an administrator blocked the account.</param>
/// <param name="CreatedAt">Registration time (UTC).</param>
/// <param name="SessionStamp">Changes when the account is blocked or unblocked; access tokens that carry an older one are refused.</param>
/// <param name="HasSecondFactor">Whether sign-in needs a code besides the password.</param>
public sealed record UserAccount(
    Guid Id, string Email, string DisplayName, string Role, bool IsBlocked, DateTimeOffset CreatedAt, string SessionStamp, bool HasSecondFactor = false);
