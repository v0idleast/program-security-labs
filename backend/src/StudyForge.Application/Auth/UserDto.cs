namespace StudyForge.Application.Auth;

/// <summary>Public profile of a user as returned by the API.</summary>
/// <param name="Id">User id.</param>
/// <param name="Email">Login email.</param>
/// <param name="DisplayName">Name shown in the UI.</param>
/// <param name="Role">Role name (<c>Student</c> or <c>Admin</c>).</param>
/// <param name="CreatedAt">Registration time (UTC).</param>
/// <param name="TwoFactorEnabled">Whether sign-in needs a code besides the password.</param>
/// <param name="MustSetUpTwoFactor">Whether some rights of the role stay closed until the second factor is turned on.</param>
public sealed record UserDto(Guid Id, string Email, string DisplayName, string Role, DateTimeOffset CreatedAt, bool TwoFactorEnabled, bool MustSetUpTwoFactor)
{
    /// <summary>Maps an identity-store account to the public DTO.</summary>
    public static UserDto From(UserAccount account, bool mustSetUpTwoFactor) =>
        new(account.Id, account.Email, account.DisplayName, account.Role, account.CreatedAt, account.HasSecondFactor, mustSetUpTwoFactor);
}
