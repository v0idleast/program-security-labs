using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Auth;
using StudyForge.Infrastructure.Persistence;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Infrastructure.Encryption;

/// <summary>Replaces the master key: adds a new one and encrypts the uploaded files and two-factor secrets again.</summary>
/// <remarks>Old keys stay in the key file for old backups. If it is interrupted, everything can still be read and it can be run again.</remarks>
public sealed class KeyRotation(MasterKeyRing keys, EncryptedFileStorage files, ISecretProtector protector, StudyForgeDbContext db)
{
    /// <summary>Does it.</summary>
    /// <returns>Version of the new key, and how many files and secrets were encrypted again.</returns>
    public async Task<(int Version, int Files, int Secrets)> RotateAsync(CancellationToken cancellationToken)
    {
        var version = keys.AddKey();
        var fileCount = await files.ReencryptAsync(includeClear: false, cancellationToken);
        var secretCount = 0;
        foreach (var twoFactor in await db.TwoFactorAuths.ToListAsync(cancellationToken))
        {
            if (protector.Unprotect(twoFactor.ProtectedSecret, twoFactor.UserId) is { } secret)
            {
                twoFactor.ReplaceEncryption(protector.Protect(secret, twoFactor.UserId));
                secretCount++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return (version, fileCount, secretCount);
    }
}
