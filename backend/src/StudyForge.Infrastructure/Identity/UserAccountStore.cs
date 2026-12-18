using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Infrastructure.Identity;

/// <summary><see cref="IUserAccountStore"/> implemented with ASP.NET Core Identity's <see cref="UserManager{TUser}"/>.</summary>
public sealed class UserAccountStore(
    UserManager<ApplicationUser> userManager,
    IPasswordHasher<ApplicationUser> passwordHasher,
    StudyForgeDbContext db,
    IClock clock) : IUserAccountStore
{
    private const int MaxUpdateAttempts = 10;
    private const int SqliteConstraint = 19;

    // Hash verified when the email is unknown, so "no such user" takes as long as "wrong password"
    // and response timing does not reveal which emails are registered.
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), Guid.NewGuid().ToString()));

    public async Task<UserAccount> CreateAsync(string email, string password, string displayName, string role, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName,
            CreatedAt = clock.UtcNow,
        };

        IdentityResult created;
        try
        {
            created = await userManager.CreateAsync(user, password);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // Two registrations with the same email at once: the unique index stopped the second one.
            db.ChangeTracker.Clear();
            throw new ConflictException("An account with this email already exists.");
        }

        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                throw new ConflictException("An account with this email already exists.");
            }

            throw ToValidationException(created);
        }

        var assigned = await userManager.AddToRoleAsync(user, role);
        if (!assigned.Succeeded)
        {
            throw new InvalidOperationException($"Could not assign role '{role}': {string.Join("; ", assigned.Errors.Select(e => e.Description))}");
        }

        return ToAccount(user, role);
    }

    public async Task<CredentialCheckResult> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            passwordHasher.VerifyHashedPassword(new ApplicationUser(), DummyHash.Value, password);
            return new CredentialCheckResult(CredentialCheckStatus.InvalidCredentials, null);
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return new CredentialCheckResult(CredentialCheckStatus.LockedOut, await ToAccountAsync(user));
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await UpdateAsync(user, userManager.AccessFailedAsync, cancellationToken);
            var status = await userManager.IsLockedOutAsync(user) ? CredentialCheckStatus.LockedOut : CredentialCheckStatus.InvalidCredentials;
            return new CredentialCheckResult(status, await ToAccountAsync(user));
        }

        await UpdateAsync(user, userManager.ResetAccessFailedCountAsync, cancellationToken);
        return new CredentialCheckResult(CredentialCheckStatus.Succeeded, await ToAccountAsync(user));
    }

    public async Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null ? null : await ToAccountAsync(user);
    }

    /// <inheritdoc/>
    public async Task<UserSession?> FindSessionAsync(Guid userId, CancellationToken cancellationToken)
    {
        // One small query without tracking: it runs on every request and must see the database as it is now.
        var user = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => new { u.SecurityStamp, u.IsBlocked, IsAdmin = db.UserRoles.Any(r => r.UserId == u.Id && db.Roles.Any(x => x.Id == r.RoleId && x.Name == UserRoles.Admin)) })
            .SingleOrDefaultAsync(cancellationToken);
        return user is null ? null : new UserSession(SessionStamp(user.SecurityStamp), user.IsAdmin ? UserRoles.Admin : UserRoles.Student, user.IsBlocked);
    }

    /// <summary>
    /// Changes an account that somebody else may be changing too (another sign-in, an administrator who blocks it): the change is then
    /// repeated on fresh data, so that the rest of the sign-in sees the account as it is now.
    /// </summary>
    private async Task UpdateAsync(ApplicationUser user, Func<ApplicationUser, Task<IdentityResult>> update, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxUpdateAttempts && !(await update(user)).Succeeded; attempt++)
        {
            await db.Entry(user).ReloadAsync(cancellationToken);
        }
    }

    private async Task<UserAccount> ToAccountAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        var role = roles.Contains(UserRoles.Admin) ? UserRoles.Admin : UserRoles.Student;
        return ToAccount(user, role);
    }

    private static UserAccount ToAccount(ApplicationUser user, string role) =>
        new(user.Id, user.Email!, user.DisplayName, role, user.IsBlocked, user.CreatedAt, SessionStamp(user.SecurityStamp));

    /// <summary>Identity's security stamp, hashed: it ends up in access tokens, which anybody holding one can read.</summary>
    private static string SessionStamp(string? securityStamp) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(securityStamp ?? string.Empty)))[..32];

    private static RequestValidationException ToValidationException(IdentityResult result) =>
        new(result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password"
                : e.Code.Contains("Email", StringComparison.Ordinal) || e.Code.Contains("UserName", StringComparison.Ordinal) ? "email"
                : "general")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
}
