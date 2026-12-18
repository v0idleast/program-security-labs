using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using StudyForge.Application.Auth;

namespace StudyForge.Api.Auth;

/// <summary>
/// <see cref="ISecretProtector"/> with ASP.NET Core Data Protection (AES-256-CBC with HMAC-SHA256, keys renewed every 90 days). The keys lie in the
/// profile of the computer account that runs the server, not in the database, so a copy of the database alone does not reveal a secret.
/// </summary>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider, ILogger<DataProtectionSecretProtector> logger) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("StudyForge.TwoFactor.v1");

    public string Protect(byte[] secret) => Convert.ToBase64String(_protector.Protect(secret));

    public byte[]? Unprotect(string protectedSecret)
    {
        try
        {
            return _protector.Unprotect(Convert.FromBase64String(protectedSecret));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            logger.LogError(ex, "A two-factor secret could not be decrypted. The data protection keys are missing or the database was changed");
            return null;
        }
    }
}
