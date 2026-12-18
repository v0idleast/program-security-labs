using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Admin;
using StudyForge.Application.Auditing;
using StudyForge.Application.Auth;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Generation;
using StudyForge.Application.Groups;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Documents;
using StudyForge.Infrastructure.Demo;
using StudyForge.Infrastructure.Documents;
using StudyForge.Infrastructure.Generation;
using StudyForge.Infrastructure.Backup;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Identity;
using StudyForge.Infrastructure.Persistence;
using StudyForge.Infrastructure.Persistence.Repositories;
using StudyForge.Infrastructure.Storage;
using StudyForge.Infrastructure.Time;

namespace StudyForge.Infrastructure;

/// <summary>Registers the infrastructure adapters (database, identity, clock, …) in the DI container.</summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    /// <summary>Rounds of the password hash, as OWASP recommends for PBKDF2 with HMAC-SHA512.</summary>
    public const int PasswordRounds = 220_000;

    /// <param name="services">The container.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="contentRootPath">Folder that relative storage paths are resolved against.</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddScoped<AuditLogMirror>();
        services.AddDbContext<StudyForgeDbContext>((sp, options) => options.UseSqlite(connectionString).AddInterceptors(sp.GetRequiredService<AuditLogMirror>()));
        services.AddSingleton<ISecurityEvents, SecurityEvents>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<DatabaseCleanup>();
        services.AddScoped<DemoSeeder>();
        services.AddHostedService<DatabaseCleanupWorker>();

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddPasswordValidator<CommonPasswordValidator>()
            .AddEntityFrameworkStores<StudyForgeDbContext>();
        // PBKDF2 with HMAC-SHA512; the default is 100 000. Older hashes are replaced when their owner signs in.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = PasswordRounds);
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));

        services.AddScoped<IUserAccountStore, UserAccountStore>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<ITwoFactorRepository, TwoFactorRepository>();
        services.AddScoped<IAdminStore, AdminStore>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IDeckRepository, DeckRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<ICardRepository, CardRepository>();
        services.AddScoped<IReviewStateRepository, ReviewStateRepository>();
        services.AddScoped<IReviewLogRepository, ReviewLogRepository>();
        services.AddScoped<IStatsRepository, StatsRepository>();
        services.AddScoped<IQuizRepository, QuizRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IChunkRepository, ChunkRepository>();

        // Document pipeline: local file storage, one extractor per format, in-memory queue and its background worker.
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.AddSingleton(sp => new LocalFileStorage(
            Path.Combine(contentRootPath, sp.GetRequiredService<IOptions<FileStorageOptions>>().Value.RootPath),
            sp.GetRequiredService<ILogger<LocalFileStorage>>()));
        services.AddSingleton<EncryptedFileStorage>();
        services.AddSingleton<IFileStorage>(sp => sp.GetRequiredService<EncryptedFileStorage>());

        // One master key in a file of its own; every purpose uses a key derived from it.
        services.Configure<EncryptionOptions>(configuration.GetSection(EncryptionOptions.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<EncryptionOptions>>().Value);
        services.AddSingleton(sp => MasterKeyRing.Open(
            sp.GetRequiredService<EncryptionOptions>().KeyFilePath, mayCreate: !sp.GetRequiredService<LocalFileStorage>().HasEncryptedFiles()));
        services.AddSingleton<DataCipher>();
        services.AddSingleton<ISecretProtector, MasterKeySecretProtector>();
        services.AddSingleton<BackupService>();
        services.AddOptions<BackupOptions>()
            .Bind(configuration.GetSection(BackupOptions.SectionName))
            .Validate(o => o.IsValid(), "Backup settings are out of range (IntervalHours and KeepNewest >= 1, KeepWeeks >= 0).")
            .ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<BackupOptions>>().Value);
        services.AddSingleton<BackupWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<BackupWorker>());
        services.AddScoped<KeyRotation>();
        services.AddSingleton<ITextExtractor>(sp => Isolated(sp, DocumentFileType.Pdf)); // PdfTextExtractor and DocxTextExtractor run in
        services.AddSingleton<ITextExtractor>(sp => Isolated(sp, DocumentFileType.Docx)); // a process of their own
        services.AddSingleton<ITextExtractor, PlainTextExtractor>();
        services.AddSingleton<TextExtractorFactory>();
        services.AddSingleton<DocumentProcessingQueue>();
        services.AddSingleton<IDocumentProcessingQueue>(sp => sp.GetRequiredService<DocumentProcessingQueue>());
        services.AddScoped<DocumentProcessor>();
        services.AddHostedService<DocumentProcessingWorker>();

        services.AddCardGeneration();
        return services;

        static IsolatedTextExtractor Isolated(IServiceProvider sp, DocumentFileType format) =>
            new(format, sp.GetRequiredService<DocumentSettings>(), sp.GetRequiredService<ILogger<IsolatedTextExtractor>>());
    }

    /// <summary>Card generation: the configured AI provider wrapped with the rule-based fallback, the job queue and its worker.</summary>
    private static void AddCardGeneration(this IServiceCollection services)
    {
        services.AddSingleton<RuleBasedCardGenerator>();
        services.AddSingleton(sp => new OllamaClient(sp.GetRequiredService<AiSettings>()));
        services.AddSingleton<OllamaModelCatalog>();
        services.AddSingleton<OllamaCardGenerator>();
        services.AddSingleton(sp => new ClaudeModelCatalog(sp.GetRequiredService<AiSettings>(), ClaudeKey()));
        services.AddSingleton(sp => new ClaudeCardGenerator(sp.GetRequiredService<ClaudeModelCatalog>(), sp.GetRequiredService<AiSettings>(), ClaudeKey()));

        services.AddSingleton<IAiModelCatalog>(sp => sp.GetRequiredService<AiSettings>().Provider switch
        {
            AiProvider.Ollama => sp.GetRequiredService<OllamaModelCatalog>(),
            AiProvider.Claude => sp.GetRequiredService<ClaudeModelCatalog>(),
            _ => new NoAiCatalog(sp.GetRequiredService<AiSettings>()),
        });
        services.AddSingleton<ICardGenerator>(sp =>
        {
            var rules = sp.GetRequiredService<RuleBasedCardGenerator>();
            return sp.GetRequiredService<AiSettings>().Provider switch
            {
                AiProvider.Ollama => new FallbackCardGenerator(sp.GetRequiredService<OllamaCardGenerator>(), rules),
                AiProvider.Claude => new FallbackCardGenerator(sp.GetRequiredService<ClaudeCardGenerator>(), rules),
                _ => rules,
            };
        });

        services.AddScoped<IGenerationJobRepository, GenerationJobRepository>();
        services.AddScoped<IAiQuotaStore, AiQuotaStore>();
        services.AddScoped<AiQuotaService>();
        services.AddScoped<GenerationProcessor>();
        services.AddSingleton<GenerationQueue>();
        services.AddSingleton<IGenerationQueue>(sp => sp.GetRequiredService<GenerationQueue>());
        services.AddHostedService<CardGenerationWorker>();

        // The key stays in the server's environment; it is read only here and never logged, stored or sent to the browser.
        static string? ClaudeKey() => Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    }
}
