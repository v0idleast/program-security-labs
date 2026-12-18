using System.Text.RegularExpressions;

namespace StudyForge.Api.Logging;

/// <summary>Last barrier against secrets in the log. The code does not log them; this catches a mistake.</summary>
public static partial class LogRedactor
{
    /// <summary>Written in place of what was removed.</summary>
    public const string Removed = "[removed]";

    private static readonly string[] SecretNames = ["password", "token", "secret", "cookie", "authorization", "email", "signingkey"];

    /// <summary>Whether a field may not be written because of its name.</summary>
    public static bool IsSecretName(string name) => Array.Exists(SecretNames, s => name.Contains(s, StringComparison.OrdinalIgnoreCase));

    /// <summary>Removes tokens and email addresses from a text.</summary>
    public static string Clean(string text) => Email().Replace(Token().Replace(text, Removed), Removed);

    [GeneratedRegex(@"Bearer\s+\S+|eyJ[\w-]+\.[\w-]+\.[\w-]*", RegexOptions.IgnoreCase)]
    private static partial Regex Token();

    [GeneratedRegex(@"[\w.+-]{1,64}@[\w-]{1,63}(\.[\w-]{1,63})+")]
    private static partial Regex Email();
}
