using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace StudyForge.Infrastructure.Encryption;

/// <summary>
/// Authenticated encryption with AES-256-GCM: what was changed, or put in the place of something else, is refused instead of decrypted.
/// </summary>
/// <remarks>
/// Format: <c>SFE1</c> (4 bytes), key version (4), nonce (12), encrypted data, tag (16). The tag also covers the header and the context, for example the
/// name of the file. The nonce is random and new for every call; with one key this is safe for about four billion calls (NIST SP 800-38D).
/// </remarks>
public sealed class DataCipher(MasterKeyRing keys)
{
    private const int HeaderBytes = 8;
    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    /// <summary>Bytes that encryption adds.</summary>
    public const int Overhead = HeaderBytes + NonceBytes + TagBytes;

    private static ReadOnlySpan<byte> Magic => "SFE1"u8;

    /// <summary>Whether data begin like something <see cref="Seal"/> made.</summary>
    public static bool IsSealed(ReadOnlySpan<byte> data) => data.Length >= Overhead && data.StartsWith(Magic);

    /// <summary>Version of the key that encrypted the data.</summary>
    public static int KeyVersionOf(ReadOnlySpan<byte> data) =>
        IsSealed(data) ? BinaryPrimitives.ReadInt32BigEndian(data[4..]) : throw new DecryptionException("The data are not encrypted.");

    /// <summary>Whether data were encrypted with the newest key.</summary>
    public bool IsCurrent(ReadOnlySpan<byte> data) => KeyVersionOf(data) == keys.CurrentVersion;

    /// <summary>Encrypts with the newest key.</summary>
    /// <param name="purpose">Chooses the key.</param>
    /// <param name="context">What the data are and where they belong; the same text is needed to decrypt. Not secret.</param>
    /// <param name="data">Data in clear.</param>
    public byte[] Seal(EncryptionPurpose purpose, string context, ReadOnlySpan<byte> data)
    {
        var version = keys.CurrentVersion;
        var result = new byte[Overhead + data.Length];
        Magic.CopyTo(result);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(4), version);
        var nonce = result.AsSpan(HeaderBytes, NonceBytes);
        RandomNumberGenerator.Fill(nonce);

        var key = keys.KeyFor(purpose, version)!;
        using var aes = new AesGcm(key, TagBytes);
        aes.Encrypt(nonce, data, result.AsSpan(HeaderBytes + NonceBytes, data.Length), result.AsSpan(^TagBytes..), Authenticated(result, context));
        CryptographicOperations.ZeroMemory(key);
        return result;
    }

    /// <summary>Checks and decrypts.</summary>
    /// <exception cref="DecryptionException">The data were changed, belong to another context, or their key is missing.</exception>
    public byte[] Open(EncryptionPurpose purpose, string context, ReadOnlySpan<byte> data)
    {
        var version = KeyVersionOf(data);
        var key = keys.KeyFor(purpose, version) ?? throw new DecryptionException($"The key file has no key {version}.");
        var result = new byte[data.Length - Overhead];
        try
        {
            using var aes = new AesGcm(key, TagBytes);
            aes.Decrypt(data.Slice(HeaderBytes, NonceBytes), data[(HeaderBytes + NonceBytes)..^TagBytes], data[^TagBytes..], result, Authenticated(data, context));
            return result;
        }
        catch (AuthenticationTagMismatchException ex)
        {
            throw new DecryptionException("The data were changed, belong somewhere else, or were encrypted with another key file.", ex);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] Authenticated(ReadOnlySpan<byte> data, string context) => [.. data[..HeaderBytes], .. Encoding.UTF8.GetBytes(context)];
}
