using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Application.Exceptions;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Infrastructure.Tests.Encryption;

public sealed class EncryptionTests : IDisposable
{
    private static readonly byte[] Secret = Encoding.UTF8.GetBytes("Лекція 4: osmosis is the diffusion of water");

    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-encryption-").FullName;
    private readonly MasterKeyRing _keys;
    private readonly DataCipher _cipher;

    public EncryptionTests()
    {
        _keys = MasterKeyRing.Open(KeyFile, mayCreate: true);
        _cipher = new DataCipher(_keys);
    }

    private string KeyFile => Path.Combine(_folder, "keys", "master.key");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void SealedData_OpenOnlyForTheSamePurposeAndContext()
    {
        var data = _cipher.Seal(EncryptionPurpose.Upload, "a/b.pdf", Secret);

        _cipher.Open(EncryptionPurpose.Upload, "a/b.pdf", data).Should().Equal(Secret);
        FluentActions.Invoking(() => _cipher.Open(EncryptionPurpose.Upload, "a/c.pdf", data)).Should().Throw<DecryptionException>();
        FluentActions.Invoking(() => _cipher.Open(EncryptionPurpose.Backup, "a/b.pdf", data)).Should().Throw<DecryptionException>();
        FluentActions.Invoking(() => _cipher.Open(EncryptionPurpose.Upload, "a/b.pdf", Secret)).Should().Throw<DecryptionException>("it was never encrypted");
    }

    [Fact]
    public void EveryChangedByte_IsNoticed()
    {
        var data = _cipher.Seal(EncryptionPurpose.Upload, "x", Secret);

        for (var i = 0; i < data.Length; i++)
        {
            var changed = (byte[])data.Clone();
            changed[i] ^= 1;
            FluentActions.Invoking(() => _cipher.Open(EncryptionPurpose.Upload, "x", changed)).Should().Throw<DecryptionException>($"byte {i} was changed");
        }

        FluentActions.Invoking(() => _cipher.Open(EncryptionPurpose.Upload, "x", data.AsSpan(0, data.Length - 1))).Should().Throw<DecryptionException>();
    }

    [Fact]
    public void TheSameText_IsEncryptedDifferentlyEveryTime()
    {
        var nonces = Enumerable.Range(0, 1000).Select(_ => Convert.ToHexString(_cipher.Seal(EncryptionPurpose.Upload, "x", Secret).AsSpan(8, 12)));

        nonces.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryPurpose_HasAKeyOfItsOwn_AndTheMasterKeyIsNotUsedItself()
    {
        var master = Convert.FromBase64String(File.ReadAllLines(KeyFile)[^1].Split(' ')[1]);
        var derived = Enum.GetValues<EncryptionPurpose>().Select(p => Convert.ToHexString(_keys.KeyFor(p, 1)!)).ToList();

        derived.Should().OnlyHaveUniqueItems().And.NotContain(Convert.ToHexString(master));
        derived[0].Should().Be(Convert.ToHexString(HKDF.DeriveKey(HashAlgorithmName.SHA256, master, 32, info: "studyforge/upload/v1"u8.ToArray())));
    }

    [Fact]
    public void AfterAddingAKey_OldDataStayReadable_AlsoForAnotherRunningServer()
    {
        var old = _cipher.Seal(EncryptionPurpose.Upload, "x", Secret);
        var other = new DataCipher(MasterKeyRing.Open(KeyFile, mayCreate: false));

        _keys.AddKey().Should().Be(2);
        var renewed = _cipher.Seal(EncryptionPurpose.Upload, "x", Secret);

        (DataCipher.KeyVersionOf(old), DataCipher.KeyVersionOf(renewed)).Should().Be((1, 2));
        _cipher.Open(EncryptionPurpose.Upload, "x", old).Should().Equal(Secret);
        other.Open(EncryptionPurpose.Upload, "x", renewed).Should().Equal(Secret);
    }

    [Fact]
    public void TheKeyFile_IsForItsOwnerOnly_AndADamagedOneIsRefusedWithoutQuotingIt()
    {
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(KeyFile).Should().Be(FilePermissions.OwnerFile);
            File.GetUnixFileMode(Path.GetDirectoryName(KeyFile)!).Should().Be(FilePermissions.OwnerFolder);
            File.SetUnixFileMode(KeyFile, FilePermissions.OwnerFile | UnixFileMode.OtherRead);
            FluentActions.Invoking(() => MasterKeyRing.Open(KeyFile, true)).Should().Throw<InvalidOperationException>().WithMessage("*chmod 600*");
            FilePermissions.Tighten(KeyFile);
        }

        File.WriteAllText(KeyFile, "1 c2hvcnQ= 2026-12-18\n");
        FluentActions.Invoking(() => MasterKeyRing.Open(KeyFile, true)).Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain("c2hvcnQ");
    }

    [Fact]
    public void AMissingKeyFile_IsNotReplacedWhenThereAreEncryptedData()
    {
        File.Delete(KeyFile);

        FluentActions.Invoking(() => MasterKeyRing.Open(KeyFile, mayCreate: false)).Should().Throw<InvalidOperationException>().WithMessage("*Put your copy*");
        File.Exists(KeyFile).Should().BeFalse();
    }

    [Fact]
    public async Task StoredFiles_AreUnreadableOnTheDisk_AndExchangedOnesAreRefused()
    {
        var (files, storage) = Storage();
        await storage.SaveAsync("a/one.txt", new MemoryStream(Secret), default);
        await storage.SaveAsync("a/two.txt", new MemoryStream([1, 2, 3]), default);

        (await files.ReadAllAsync("a/one.txt", default)).AsSpan().IndexOf("osmosis"u8).Should().Be(-1);
        (await ReadAsync(storage, "a/one.txt")).Should().Equal(Secret);
        files.HasEncryptedFiles().Should().BeTrue();

        File.Copy(Path.Combine(files.RootPath, "a", "two.txt"), Path.Combine(files.RootPath, "a", "one.txt"), overwrite: true);
        await FluentActions.Invoking(() => storage.OpenReadAsync("a/one.txt", default)).Should().ThrowAsync<StoredFileDamagedException>();
        File.WriteAllText(Path.Combine(files.RootPath, "a", "one.txt"), "somebody else's text in clear, long enough to be no accident");
        await FluentActions.Invoking(() => storage.OpenReadAsync("a/one.txt", default)).Should().ThrowAsync<StoredFileDamagedException>();
        await FluentActions.Invoking(() => storage.OpenReadAsync("b/none.txt", default)).Should().ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task FilesInClear_AreEncryptedOnlyOnRequest_AndOldKeysAreReplaced()
    {
        var (files, storage) = Storage();
        await files.SaveAsync("a/clear.txt", new MemoryStream(Secret), default);
        await storage.SaveAsync("a/sealed.txt", new MemoryStream(Secret), default);

        files.HasFilesInClear().Should().BeTrue();
        (await storage.ReencryptAsync(includeClear: false, default)).Should().Be(0);
        (await storage.ReencryptAsync(includeClear: true, default)).Should().Be(1);
        files.HasFilesInClear().Should().BeFalse();
        _keys.AddKey();
        (await storage.ReencryptAsync(includeClear: false, default)).Should().Be(2);

        foreach (var key in files.ListKeys())
        {
            DataCipher.KeyVersionOf(await files.ReadAllAsync(key, default)).Should().Be(2);
            (await ReadAsync(storage, key)).Should().Equal(Secret);
        }
    }

    [Fact]
    public void ATwoFactorSecret_WorksOnlyForItsAccount()
    {
        var protector = new MasterKeySecretProtector(_cipher, NullLogger<MasterKeySecretProtector>.Instance);
        var owner = Guid.NewGuid();
        var stored = protector.Protect(Secret, owner);

        protector.Unprotect(stored, owner).Should().Equal(Secret);
        protector.Unprotect(stored, Guid.NewGuid()).Should().BeNull();
        protector.Unprotect("not base64!", owner).Should().BeNull();
    }

    [Fact]
    public void NewFiles_AreForTheirOwnerOnly()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        FilePermissions.RestrictNewFiles();
        var file = Path.Combine(_folder, "new.txt");
        File.WriteAllText(file, "x");
        var folder = Directory.CreateDirectory(Path.Combine(_folder, "new")).FullName;

        File.GetUnixFileMode(file).Should().Be(FilePermissions.OwnerFile);
        File.GetUnixFileMode(folder).Should().Be(FilePermissions.OwnerFolder);
    }

    private (LocalFileStorage Files, EncryptedFileStorage Storage) Storage()
    {
        var files = new LocalFileStorage(Path.Combine(_folder, "uploads"), NullLogger<LocalFileStorage>.Instance);
        return (files, new EncryptedFileStorage(files, _cipher, NullLogger<EncryptedFileStorage>.Instance));
    }

    private static async Task<byte[]> ReadAsync(EncryptedFileStorage storage, string key)
    {
        await using var stream = await storage.OpenReadAsync(key, default);
        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy);
        return copy.ToArray();
    }
}
