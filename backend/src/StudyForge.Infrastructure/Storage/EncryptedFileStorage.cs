using Microsoft.Extensions.Logging;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Exceptions;
using StudyForge.Infrastructure.Encryption;

namespace StudyForge.Infrastructure.Storage;

/// <summary>
/// Encrypts uploaded files before they reach the disk. The key of a file is part of what is authenticated, so two files cannot be exchanged.
/// Files are small (10 MB at most), so they are handled in memory and nothing in clear touches the disk.
/// </summary>
public sealed class EncryptedFileStorage(LocalFileStorage files, DataCipher cipher, ILogger<EncryptedFileStorage> logger) : IFileStorage
{
    /// <inheritdoc/>
    public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var clear = new MemoryStream();
        await content.CopyToAsync(clear, cancellationToken);
        using var encrypted = new MemoryStream(cipher.Seal(EncryptionPurpose.Upload, key, clear.GetBuffer().AsSpan(0, (int)clear.Length)));
        await files.SaveAsync(key, encrypted, cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="StoredFileDamagedException">The file was changed or exchanged on the disk, is not encrypted, or its key is missing.</exception>
    public async Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var data = await files.ReadAllAsync(key, cancellationToken);
        try
        {
            return new MemoryStream(cipher.Open(EncryptionPurpose.Upload, key, data), writable: false);
        }
        catch (DecryptionException ex)
        {
            logger.LogError(ex, "The stored file {Key} was refused", key);
            throw new StoredFileDamagedException(key, ex);
        }
    }

    /// <inheritdoc/>
    public Task DeleteAsync(string key, CancellationToken cancellationToken) => files.DeleteAsync(key, cancellationToken);

    /// <summary>Encrypts files from versions that stored them in clear, and files encrypted with an older key.</summary>
    /// <param name="includeClear">Also files in clear. Only on request of the operator: a file in clear can also be one that somebody exchanged.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Number of files written again.</returns>
    public async Task<int> ReencryptAsync(bool includeClear, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var key in files.ListKeys())
        {
            var data = await files.ReadAllAsync(key, cancellationToken);
            var isSealed = DataCipher.IsSealed(data);
            if (isSealed ? cipher.IsCurrent(data) : !includeClear)
            {
                continue;
            }

            using var clear = new MemoryStream(isSealed ? cipher.Open(EncryptionPurpose.Upload, key, data) : data);
            await SaveAsync(key, clear, cancellationToken);
            count++;
        }

        return count;
    }
}
