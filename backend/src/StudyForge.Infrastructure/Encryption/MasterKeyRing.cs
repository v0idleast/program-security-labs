using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace StudyForge.Infrastructure.Encryption;

/// <summary>
/// The master keys, kept in a file outside the database and the uploads. The newest one encrypts; older ones stay to read what they encrypted.
/// </summary>
/// <remarks>One line per key: <c>version base64-key date</c>. The master keys themselves encrypt nothing, see <see cref="KeyFor"/>.</remarks>
public sealed class MasterKeyRing
{
    /// <summary>Length of a key in bytes (AES-256).</summary>
    public const int KeyBytes = 32;

    private readonly string _path;
    private readonly Lock _lock = new();
    private SortedDictionary<int, byte[]> _keys;

    private MasterKeyRing(string path, SortedDictionary<int, byte[]> keys)
    {
        _path = path;
        _keys = keys;
    }

    /// <summary>Version of the key that encrypts now.</summary>
    public int CurrentVersion
    {
        get
        {
            lock (_lock)
            {
                return _keys.Keys.Last();
            }
        }
    }

    /// <summary>Loads the key file, or creates it with one random key.</summary>
    /// <param name="path">Path of the file.</param>
    /// <param name="mayCreate"><c>false</c> when there is encrypted data already: a new key could not read it and would only hide the loss.</param>
    /// <exception cref="InvalidOperationException">The file is missing, damaged or open to other accounts.</exception>
    public static MasterKeyRing Open(string path, bool mayCreate)
    {
        if (!File.Exists(path))
        {
            if (!mayCreate)
            {
                throw new InvalidOperationException(
                    $"The key file '{path}' is missing, but there are encrypted files. Put your copy of the key file back; without it they cannot be read.");
            }

            Write(path, new SortedDictionary<int, byte[]> { [1] = RandomNumberGenerator.GetBytes(KeyBytes) }, isNew: true);
        }

        return new MasterKeyRing(path, Read(path));
    }

    /// <summary>The key of a purpose, derived with HKDF-SHA256 (RFC 5869), so that a key used for one thing says nothing about another.</summary>
    /// <param name="purpose">What it is for.</param>
    /// <param name="version">Version of the master key.</param>
    /// <returns>The key, or <c>null</c> when there is no such version.</returns>
    public byte[]? KeyFor(EncryptionPurpose purpose, int version)
    {
        byte[]? master;
        lock (_lock)
        {
            if (!_keys.TryGetValue(version, out master))
            {
                _keys = Read(_path); // another process may have added a key
                _keys.TryGetValue(version, out master);
            }
        }

        return master is null ? null : HKDF.DeriveKey(HashAlgorithmName.SHA256, master, KeyBytes, info: Encoding.ASCII.GetBytes(InfoOf(purpose)));
    }

    /// <summary>Adds a new random key, which encrypts from now on.</summary>
    /// <returns>Its version.</returns>
    public int AddKey()
    {
        lock (_lock)
        {
            var keys = Read(_path);
            var version = keys.Keys.Last() + 1;
            keys[version] = RandomNumberGenerator.GetBytes(KeyBytes);
            Write(_path, keys, isNew: false);
            _keys = keys;
            return version;
        }
    }

    private static string InfoOf(EncryptionPurpose purpose) => purpose switch
    {
        EncryptionPurpose.Upload => "studyforge/upload/v1",
        EncryptionPurpose.TwoFactor => "studyforge/two-factor/v1",
        EncryptionPurpose.Backup => "studyforge/backup/v1",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
    };

    private static SortedDictionary<int, byte[]> Read(string path)
    {
        if (FilePermissions.IsOpenToOthers(path))
        {
            throw new InvalidOperationException($"Other accounts of this computer can read the key file '{path}'. Run: chmod 600 '{path}'");
        }

        var keys = new SortedDictionary<int, byte[]>();
        foreach (var line in File.ReadAllLines(path).Where(l => !string.IsNullOrWhiteSpace(l) && l[0] != '#'))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var key = new byte[KeyBytes];
            if (parts.Length < 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var version)
                || version < 1
                || !Convert.TryFromBase64String(parts[1], key, out var length)
                || length != KeyBytes
                || !keys.TryAdd(version, key))
            {
                throw new InvalidOperationException($"The key file '{path}' is damaged."); // never quotes the line
            }
        }

        return keys.Count > 0 ? keys : throw new InvalidOperationException($"The key file '{path}' has no key.");
    }

    private static void Write(string path, SortedDictionary<int, byte[]> keys, bool isNew)
    {
        var folder = Path.GetDirectoryName(path)!;
        if (!Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
            FilePermissions.Tighten(folder);
        }

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var dates = isNew ? [] : File.ReadAllLines(path).Select(l => l.Split(' ')).Where(p => p.Length > 2 && p[0] != "#").ToDictionary(p => p[0], p => p[2]);
        var text = new StringBuilder("# Master keys of StudyForge. Keep a copy in a safe place that is not the place of the backups.\n");
        foreach (var (version, key) in keys)
        {
            var number = version.ToString(CultureInfo.InvariantCulture);
            text.Append(number).Append(' ').Append(Convert.ToBase64String(key)).Append(' ').Append(dates.GetValueOrDefault(number, today)).Append('\n');
        }

        // Complete or not at all: a half-written key file would lose everything.
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = FilePermissions.OwnerFile;
        }

        using (var file = new FileStream(temporary, options))
        {
            file.Write(Encoding.ASCII.GetBytes(text.ToString()));
            file.Flush(flushToDisk: true);
        }

        try
        {
            File.Move(temporary, path, overwrite: !isNew);
        }
        catch (IOException) when (isNew && File.Exists(path))
        {
            File.Delete(temporary); // another server created it at the same moment; that one counts
        }
    }
}
