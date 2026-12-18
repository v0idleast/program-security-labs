using System.Security.Cryptography;

namespace StudyForge.Domain.Groups;

/// <summary>Codes that let a student join a group: eight random characters without look-alikes (no 0/O, 1/I/L).</summary>
public static class JoinCode
{
    /// <summary>Number of characters.</summary>
    public const int Length = 8;

    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Creates an unpredictable code.</summary>
    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <summary>Reads a code as people type it: any case, with spaces or dashes. <c>null</c> when it cannot be a code.</summary>
    public static string? Parse(string? input)
    {
        var code = string.Concat((input ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();
        return code.Length == Length && code.All(Alphabet.Contains) ? code : null;
    }
}
