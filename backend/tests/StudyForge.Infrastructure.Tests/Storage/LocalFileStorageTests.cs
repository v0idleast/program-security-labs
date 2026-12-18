using Microsoft.Extensions.Logging.Abstractions;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Infrastructure.Tests.Storage;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"studyforge-storage-{Guid.NewGuid():N}");
    private readonly LocalFileStorage _storage;

    public LocalFileStorageTests()
    {
        _storage = new LocalFileStorage(_root, NullLogger<LocalFileStorage>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task SavedFiles_CanBeReadBack_AndLeaveNoTemporaryFiles()
    {
        await _storage.SaveAsync("owner1/doc1.pdf", new MemoryStream([1, 2, 3]), default);

        await using (var stream = await _storage.OpenReadAsync("owner1/doc1.pdf", default))
        {
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            copy.ToArray().Should().Equal(1, 2, 3);
        }

        Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Should().Equal(Path.Combine(_storage.RootPath, "owner1", "doc1.pdf"));
    }

    [Fact]
    public async Task Delete_RemovesTheFileAndItsEmptyFolder_AndIgnoresMissingFiles()
    {
        await _storage.SaveAsync("owner1/doc1.txt", new MemoryStream([1]), default);

        await _storage.DeleteAsync("owner1/doc1.txt", default);
        await _storage.DeleteAsync("owner1/doc1.txt", default);

        Directory.Exists(Path.Combine(_root, "owner1")).Should().BeFalse();
        Directory.Exists(_root).Should().BeTrue();
    }

    [Fact]
    public async Task OpeningAMissingFile_ThrowsFileNotFound() =>
        await FluentActions.Invoking(() => _storage.OpenReadAsync("owner1/none.pdf", default)).Should().ThrowAsync<FileNotFoundException>();

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("owner/../../outside.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("..\\outside.txt")]
    [InlineData("owner\\doc.txt")]
    [InlineData("a/b/c.txt")]
    [InlineData("Owner/Doc.PDF")]
    [InlineData("owner/doc")]
    [InlineData("owner/.txt")]
    [InlineData("owner/doc.txt/")]
    [InlineData("")]
    [InlineData("owner/doc name.txt")]
    public async Task InvalidKeys_AreRefused(string key)
    {
        await FluentActions.Invoking(() => _storage.SaveAsync(key, new MemoryStream([1]), default)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Invoking(() => _storage.OpenReadAsync(key, default)).Should().ThrowAsync<ArgumentException>();
        await _storage.DeleteAsync(key, default); // logged and ignored, never deletes outside the root
        File.Exists(Path.Combine(Path.GetDirectoryName(_root)!, "outside.txt")).Should().BeFalse();
    }
}
