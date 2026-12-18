using System.Security.Cryptography;
using System.Text;

namespace StudyForge.Domain.Users;

/// <summary>
/// Codes for signing in without the phone. Each works once. Only hashes are stored; a fast hash is enough, because the codes are random
/// (about 49 bits) and not chosen by a person.
/// </summary>
public static class RecoveryCode
{
    /// <summary>Codes made at once.</summary>
    public const int Count = 10;

    /// <summary>Characters of a code, without the dash.</summary>
    public const int Length = 10;

    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>Makes a new set of codes in the form <c>ABCDE-FGHJK</c>.</summary>
    public static IReadOnlyList<string> GenerateSet() =>
        [.. Enumerable.Range(0, Count).Select(_ => RandomNumberGenerator.GetString(Alphabet, Length)).Select(c => $"{c[..5]}-{c[5..]}")];

    /// <summary>SHA-256 hash (hex) of a code; case, spaces and dashes do not matter.</summary>
    public static string Hash(string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));

    /// <summary>Removes spaces and dashes and writes the rest in capitals.</summary>
    public static string Normalize(string code) =>
        string.Concat((code ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();
}
