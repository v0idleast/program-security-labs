using System.Security.Cryptography;

namespace StudyForge.Application.Auth;

/// <summary>Generates refresh-token secrets and the hashes stored in the database.</summary>
public static class RefreshTokenSecret
{
    private const int SecretBytes = 32;

    /// <summary>Creates a cryptographically random, URL-safe secret (256 bits).</summary>
    public static string Generate() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>SHA-256 of the secret as lowercase hex. A database leak therefore exposes no usable tokens.</summary>
    public static string Hash(string secret) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret)));
}
