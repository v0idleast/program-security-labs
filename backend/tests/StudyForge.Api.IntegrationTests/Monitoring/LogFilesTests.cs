using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudyForge.Api.Logging;

namespace StudyForge.Api.IntegrationTests.Monitoring;

public sealed class LogFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-logs-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void FilesOlderThanTheRetention_AreDeleted_AndOthersAreLeftAlone()
    {
        string Day(int ago) => Path.Combine(_folder, $"studyforge-{DateTime.UtcNow.AddDays(-ago):yyyyMMdd}-001.jsonl");
        foreach (var path in new[] { Day(40), Day(31), Day(29), Path.Combine(_folder, "notes.txt") })
        {
            File.WriteAllText(path, "{}\n");
        }

        Write(new FileLogOptions { Folder = _folder }, "x");

        Directory.GetFiles(_folder).Should().BeEquivalentTo([Day(29), Day(0), Path.Combine(_folder, "notes.txt")]);
    }

    [Fact]
    public void AFullFile_IsContinuedInANewOne()
    {
        var text = new string('x', 300_000);

        Write(new FileLogOptions { Folder = _folder, MaxFileMegabytes = 1 }, text, text, text);

        JsonFileLoggerProvider.FilesIn(_folder).Should().HaveCount(2);
    }

    private static void Write(FileLogOptions options, params string[] messages)
    {
        using var provider = new JsonFileLoggerProvider(Options.Create(options), new HttpContextAccessor(), new Host());
        foreach (var message in messages)
        {
            provider.CreateLogger("Test").LogInformation("{Text}", message);
        }
    }

    private sealed class Host : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Test";
    }
}
