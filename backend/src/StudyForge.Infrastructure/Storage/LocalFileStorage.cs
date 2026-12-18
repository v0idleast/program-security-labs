using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Abstractions;
using StudyForge.Infrastructure.Encryption;

namespace StudyForge.Infrastructure.Storage;

/// <summary>
/// Stores files in a folder on the local disk. Keys must look like <c>abc123/def456.pdf</c> (lower-case
/// letters and digits, one optional folder level, a short extension), and every resolved path is checked
/// to stay inside the root folder, so a key can never reach another location (no path traversal).
/// Files are written to a temporary name first and renamed when complete.
/// </summary>
public sealed partial class LocalFileStorage : IFileStorage
{
    private readonly string _root;
    private readonly ILogger<LocalFileStorage> _logger;

    /// <summary>Creates the storage in <paramref name="rootPath"/> (created when missing).</summary>
    public LocalFileStorage(string rootPath, ILogger<LocalFileStorage> logger)
    {
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath)) + Path.DirectorySeparatorChar;
        _logger = logger;
        Directory.CreateDirectory(_root);
        FilePermissions.Tighten(_root); // closes everything in it too
    }

    /// <summary>Absolute path of the root folder.</summary>
    public string RootPath => _root;

    public async Task SaveAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(file, cancellationToken);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        var path = PathFor(key);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("The stored file does not exist.", key);
        }

        return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
    }

    /// <summary>Reads a whole stored file.</summary>
    /// <exception cref="FileNotFoundException">Nothing is stored under the key.</exception>
    public async Task<byte[]> ReadAllAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(PathFor(key), cancellationToken);
        }
        catch (DirectoryNotFoundException ex)
        {
            throw new FileNotFoundException("The stored file does not exist.", key, ex);
        }
    }

    /// <summary>Whether at least one stored file is encrypted.</summary>
    public bool HasEncryptedFiles() => ListKeys().Any(IsEncrypted);

    /// <summary>Whether at least one stored file is in clear, as versions before encryption stored them.</summary>
    public bool HasFilesInClear() => !ListKeys().All(IsEncrypted);

    private bool IsEncrypted(string key)
    {
        var start = new byte[DataCipher.Overhead];
        using var file = File.OpenRead(PathFor(key));
        return DataCipher.IsSealed(start.AsSpan(0, file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false)));
    }

    /// <summary>Keys of all stored files.</summary>
    public IEnumerable<string> ListKeys() => Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)
        .Select(f => Path.GetRelativePath(_root, f).Replace(Path.DirectorySeparatorChar, '/'))
        .Where(k => KeyPattern().IsMatch(k))
        .ToList();

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        string path;
        try
        {
            path = PathFor(key);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Refused to delete invalid storage key {Key}", key);
            return Task.CompletedTask;
        }

        TryDelete(path);
        var folder = Path.GetDirectoryName(path)!;
        if (!string.Equals(folder + Path.DirectorySeparatorChar, _root, StringComparison.Ordinal))
        {
            TryDeleteEmptyFolder(folder);
        }

        return Task.CompletedTask;
    }

    /// <summary>Validates the key and maps it to an absolute path inside the root.</summary>
    /// <exception cref="ArgumentException">The key is malformed or would leave the root folder.</exception>
    internal string PathFor(string key)
    {
        if (string.IsNullOrEmpty(key) || !KeyPattern().IsMatch(key))
        {
            throw new ArgumentException("Invalid storage key.", nameof(key));
        }

        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(_root, StringComparison.Ordinal)
            ? path
            : throw new ArgumentException("Invalid storage key.", nameof(key));
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete stored file {Path}", path);
        }
    }

    private static void TryDeleteEmptyFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Another upload may have just created a file in it; keeping an empty folder is harmless.
        }
    }

    [GeneratedRegex("^([a-z0-9]{1,64}/)?[a-z0-9]{1,64}\\.[a-z0-9]{1,8}$")]
    private static partial Regex KeyPattern();
}
