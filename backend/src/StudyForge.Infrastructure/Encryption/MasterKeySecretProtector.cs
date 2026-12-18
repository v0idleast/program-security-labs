using Microsoft.Extensions.Logging;
using StudyForge.Application.Auth;

namespace StudyForge.Infrastructure.Encryption;

/// <summary><see cref="ISecretProtector"/> with <see cref="DataCipher"/>. A secret copied into the row of another account does not work there.</summary>
public sealed class MasterKeySecretProtector(DataCipher cipher, ILogger<MasterKeySecretProtector> logger) : ISecretProtector
{
    /// <inheritdoc/>
    public string Protect(byte[] secret, Guid userId) => Convert.ToBase64String(cipher.Seal(EncryptionPurpose.TwoFactor, userId.ToString("N"), secret));

    /// <inheritdoc/>
    public byte[]? Unprotect(string protectedSecret, Guid userId)
    {
        try
        {
            return cipher.Open(EncryptionPurpose.TwoFactor, userId.ToString("N"), Convert.FromBase64String(protectedSecret));
        }
        catch (Exception ex) when (ex is DecryptionException or FormatException)
        {
            logger.LogError(ex, "The two-factor secret of account {UserId} could not be decrypted", userId);
            return null;
        }
    }
}
