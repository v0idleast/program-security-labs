using Microsoft.AspNetCore.Identity;

namespace StudyForge.Infrastructure.Identity;

/// <summary>Refuses passwords that are tried first by everybody who guesses, and passwords that consist mainly of the name in the email.</summary>
/// <remarks>Runs for registration, password changes and the first administrator.</remarks>
internal sealed class CommonPasswordValidator : IPasswordValidator<ApplicationUser>
{
    private const int ShortestNameChecked = 4;

    private static readonly Lazy<HashSet<string>> Common = new(() =>
    {
        using var stream = typeof(CommonPasswordValidator).Assembly.GetManifestResourceStream("StudyForge.Infrastructure.Identity.CommonPasswords.txt")!;
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(l => l[0] != '#')];
    });

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        var typed = (password ?? string.Empty).ToLowerInvariant();
        if (Common.Value.Contains(typed))
        {
            return Refuse("PasswordTooCommon", "This password is used by many people and is guessed first. Choose another one.");
        }

        var name = user.Email?.Split('@')[0].ToLowerInvariant() ?? string.Empty;
        return name.Length >= ShortestNameChecked && typed.Contains(name, StringComparison.Ordinal)
            && typed.Replace(name, string.Empty, StringComparison.Ordinal).Length < manager.Options.Password.RequiredLength
            ? Refuse("PasswordContainsName", "The name from your email address does not count: use at least 8 other characters.")
            : Task.FromResult(IdentityResult.Success);
    }

    private static Task<IdentityResult> Refuse(string code, string description) =>
        Task.FromResult(IdentityResult.Failed(new IdentityError { Code = code, Description = description }));
}
