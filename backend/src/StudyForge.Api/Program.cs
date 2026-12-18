using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using StudyForge.Api.Auth;
using StudyForge.Api.Configuration;
using StudyForge.Api.ErrorHandling;
using StudyForge.Api.Health;
using StudyForge.Api.Logging;
using StudyForge.Api.Maintenance;
using StudyForge.Api.Monitoring;
using StudyForge.Api.OpenApi;
using StudyForge.Application.Admin;
using StudyForge.Application.Auditing;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Generation;
using StudyForge.Application.Groups;
using StudyForge.Application.ImportExport;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Infrastructure;
using StudyForge.Infrastructure.Demo;
using StudyForge.Infrastructure.Documents;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Identity;
using StudyForge.Infrastructure.Persistence;
using StudyForge.Infrastructure.Storage;

const string DevCorsPolicy = "DevFrontend";

if (DocumentReaderProcess.IsRequested(args))
{
    return await DocumentReaderProcess.RunAsync(args); // started by the server to read one uploaded file
}

FilePermissions.RestrictNewFiles();
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<FileLogOptions>()
    .Bind(builder.Configuration.GetSection(FileLogOptions.SectionName))
    .Validate(o => o.IsValid(), "FileLog settings are out of range (RetentionDays and MaxFileMegabytes >= 1).")
    .ValidateOnStart();
builder.Services.AddSingleton<ILoggerProvider, JsonFileLoggerProvider>();
builder.Services.AddSingleton<SystemMonitor>();

// The web server on this computer passes the address of the visitor on; nobody else is believed.
builder.Services.Configure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.XForwardedFor);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Enums travel as names ("Draft", "MultipleChoice"); the card "kind" discriminator may appear anywhere in the object.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.JsonSerializerOptions.AllowOutOfOrderMetadataProperties = true;
    });
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.AddStudyForgeAuthentication();
builder.Services.AddScoped<AuditTrail>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AuditingAuthorizationResultHandler>();
builder.Services.AddOptions<AuditSettings>()
    .Bind(builder.Configuration.GetSection(AuditSettings.SectionName))
    .Validate(s => s.IsValid(), $"Audit:RetentionDays must be at least {AuditSettings.MinRetentionDays}.")
    .ValidateOnStart();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<AuditSettings>>().Value);
builder.Services.AddScoped<AdminService>();
builder.Services.AddSingleton<IDeckExporter, JsonDeckExporter>();
builder.Services.AddSingleton<IDeckExporter, CsvDeckExporter>();
builder.Services.AddSingleton<IDeckImporter, JsonDeckImporter>();
builder.Services.AddSingleton<IDeckImporter, CsvDeckImporter>();
builder.Services.AddScoped<ImportExportService>();
builder.Services.AddScoped<DeckService>();
builder.Services.AddScoped<CardService>();
builder.Services.AddScoped<GroupService>();
builder.Services.AddScoped<SharedDeckService>();
builder.Services.AddScoped<ReviewService>();
builder.Services.AddSingleton(new QuizBuilder(Random.Shared));
builder.Services.AddScoped<QuizService>();
builder.Services.AddScoped<StatsService>();
builder.Services.AddScoped<DocumentService>();
builder.Services.AddOptions<DocumentSettings>()
    .Bind(builder.Configuration.GetSection(DocumentSettings.SectionName))
    .Validate(s => s.IsValid(), "Documents settings are out of range (MaxChunkTokens >= 100, other limits > 0).")
    .ValidateOnStart();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<DocumentSettings>>().Value);
builder.Services.AddOptions<AiSettings>()
    .Bind(builder.Configuration.GetSection(AiSettings.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AiSettings>, AiSettingsValidator>();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<AiSettings>>().Value);
builder.Services.AddScoped<GenerationService>();
builder.Services.AddScoped<GenerationStopper>();
builder.Services.AddOptions<ReviewSettings>()
    .Bind(builder.Configuration.GetSection(ReviewSettings.SectionName))
    .Validate(s => s.NewCardsPerDay >= 0 && s.MaxDueCards > 0, "Review:NewCardsPerDay must be >= 0 and Review:MaxDueCards > 0.")
    .ValidateOnStart();
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<ReviewSettings>>().Value);
// The scheduling strategy is chosen once from configuration; ReviewService only sees IReviewScheduler.
builder.Services.AddSingleton<IReviewScheduler>(sp => sp.GetRequiredService<ReviewSettings>().Scheduler == ReviewSchedulerKind.Leitner
    ? new LeitnerScheduler()
    : new Sm2Scheduler());
builder.Services.AddHealthChecks().AddDbContextCheck<StudyForgeDbContext>("database");

builder.Services.AddStudyForgeSwagger();

builder.Services.AddCors(options => options.AddPolicy(DevCorsPolicy, policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (await MaintenanceCommands.TryRunAsync(args, app) is { } exitCode)
{
    return exitCode;
}

_ = app.Services.GetRequiredService<MasterKeyRing>(); // a missing or open key file stops the start, not the first upload

if (app.Services.GetRequiredService<LocalFileStorage>().HasFilesInClear())
{
    app.Logger.LogWarning("Some uploaded files are not encrypted and will not be read. If they are from an older version, stop the server and start it once with --encrypt-uploads.");
}

if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await app.Services.MigrateDatabaseAsync();
}

if (args.Contains("--seed-demo"))
{
    // Fills an empty database and ends; see scripts/run-demo.sh.
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync();
    return 0;
}

await app.Services.SeedIdentityAsync();

app.UseForwardedHeaders();
app.UseMiddleware<RequestLog>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "StudyForge API");
    app.UseCors(DevCorsPolicy);
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapHealthChecks("/api/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync })
    .AllowAnonymous();
// Secure by default: every controller action requires a signed-in user unless it opts out with [AllowAnonymous].
app.MapControllers().RequireAuthorization();

await app.RunAsync();
return 0;

/// <summary>Entry point; partial so integration tests can reference it via WebApplicationFactory.</summary>
public partial class Program;
