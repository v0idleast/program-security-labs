namespace StudyForge.Application.Auth;

/// <summary>Public profile of a user as returned by the API.</summary>
/// <param name="Id">User id.</param>
/// <param name="Email">Login email.</param>
/// <param name="DisplayName">Name shown in the UI.</param>
/// <param name="Role">Role name (<c>Student</c> or <c>Admin</c>).</param>
/// <param name="CreatedAt">Registration time (UTC).</param>
public sealed record UserDto(Guid Id, string Email, string DisplayName, string Role, DateTimeOffset CreatedAt)
{
    /// <summary>Maps an identity-store account to the public DTO.</summary>
    public static UserDto From(UserAccount account) =>
        new(account.Id, account.Email, account.DisplayName, account.Role, account.CreatedAt);
}
