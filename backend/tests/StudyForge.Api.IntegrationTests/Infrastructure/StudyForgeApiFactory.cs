using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Generation;
using StudyForge.Infrastructure.Generation;

namespace StudyForge.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a private in-memory SQLite database, so tests never touch
/// <c>studyforge.db</c>. A shared-cache in-memory database lives while at least one connection is
/// open, so the factory keeps one open for its whole lifetime. Uploaded files go to a private
/// temporary folder that is deleted with the factory (unless the test supplied its own folder).
/// </summary>
public sealed class StudyForgeApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@studyforge.test";
    public const string AdminPassword = "admin-pass-42";

    private readonly string _connectionString;
    private readonly SqliteConnection _keepAlive;
    private readonly bool _ownsStorage;
    private readonly IReadOnlyDictionary<string, string> _settings;

    public StudyForgeApiFactory()
        : this($"Data Source=studyforge-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared", null, null)
    {
    }

    /// <summary>Uses the given database and storage folder (so a second factory can "restart" on the same data) and extra settings.</summary>
    internal StudyForgeApiFactory(string connectionString, string? storagePath, IReadOnlyDictionary<string, string>? settings = null)
    {
        _settings = settings ?? new Dictionary<string, string>();
        _connectionString = connectionString;
        _ownsStorage = storagePath is null;
        StoragePath = storagePath ?? Path.Combine(Path.GetTempPath(), $"studyforge-tests-{Guid.NewGuid():N}");
        _keepAlive = new SqliteConnection(_connectionString);
        _keepAlive.Open();
    }

    /// <summary>Log lines of the hosted API (Information and above, application categories only).</summary>
    public CollectingLoggerProvider Logs { get; } = new();

    /// <summary>When set, the API uses the Ollama provider with this stub in place of the network.</summary>
    internal HttpMessageHandler? OllamaHandler { get; init; }

    /// <summary>Folder where this API instance stores uploaded files.</summary>
    public string StoragePath { get; }

    /// <summary>Master keys of this API instance, beside (not in) the folder with the files.</summary>
    public string KeyFile => StoragePath + ".key";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Default", _connectionString);
        builder.UseSetting("RateLimiting:CredentialsPerMinute", "10000");
        builder.UseSetting("SeedAdmin:Email", AdminEmail);
        builder.UseSetting("SeedAdmin:Password", AdminPassword);
        builder.UseSetting("Storage:RootPath", StoragePath);
        builder.UseSetting("TwoFactor:RequiredForAdmins", "false"); // switched on in TwoFactorTests
        builder.UseSetting("Encryption:KeyFile", KeyFile);
        builder.UseSetting("FileLog:Folder", ""); // switched on in LoggingTests
        builder.UseSetting("Ai:Provider", "RuleBased"); // tests never talk to a real model; see FakeOllama
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        if (OllamaHandler is { } handler)
        {
            builder.UseSetting("Ai:Provider", "Ollama");
            builder.ConfigureTestServices(services => services.AddSingleton(sp => new OllamaClient(sp.GetRequiredService<AiSettings>(), handler)));
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _keepAlive.Dispose();
            if (_ownsStorage && Directory.Exists(StoragePath))
            {
                Directory.Delete(StoragePath, recursive: true);
                File.Delete(KeyFile);
            }
        }
    }
}
