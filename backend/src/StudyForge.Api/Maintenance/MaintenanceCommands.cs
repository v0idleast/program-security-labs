using System.Globalization;
using StudyForge.Api.Monitoring;
using StudyForge.Application.Abstractions;
using StudyForge.Infrastructure;
using StudyForge.Infrastructure.Backup;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Persistence;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Api.Maintenance;

/// <summary>Work of the operator that is done from the command line instead of starting the server.</summary>
public static class MaintenanceCommands
{
    private const string Backup = "--backup";
    private const string Verify = "--verify-backup";
    private const string Restore = "--restore";
    private const string EncryptUploads = "--encrypt-uploads";
    private const string RotateKey = "--rotate-key";
    private const string Monitor = "--monitor";

    /// <summary>Runs the command in the arguments, if there is one.</summary>
    /// <returns>Exit code, or <c>null</c> when the server shall start.</returns>
    public static async Task<int?> TryRunAsync(string[] args, WebApplication app)
    {
        var command = Array.Find(args, a => a is Backup or Verify or Restore or EncryptUploads or RotateKey or Monitor);
        if (command is null)
        {
            return null;
        }

        if (command == Monitor)
        {
            var alerts = await app.Services.GetRequiredService<SystemMonitor>().CheckAsync(default);
            Console.WriteLine(alerts.Count == 0 ? "OK" : string.Join('\n', alerts.Select(a => $"ALERT {a.Name}: {a.Text}")));
            return alerts.Count == 0 ? 0 : 1;
        }

        try
        {
            Console.WriteLine(await RunAsync(command, args.ElementAtOrDefault(Array.IndexOf(args, command) + 1), app));
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DecryptionException or IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"Not done: {ex.Message}");
            return 1;
        }
    }

    private static async Task<string> RunAsync(string command, string? value, WebApplication app)
    {
        var keyFile = app.Services.GetRequiredService<EncryptionOptions>().KeyFilePath;
        if (command is Verify or Restore && !File.Exists(keyFile))
        {
            throw new InvalidOperationException($"The key file '{keyFile}' is missing. Put your copy there first: a backup cannot be read without it.");
        }

        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var connection = app.Configuration.GetConnectionString(DependencyInjection.ConnectionStringName)!;
        switch (command)
        {
            case Backup:
                var (path, made) = await services.GetRequiredService<BackupService>().CreateAsync(connection, Needed(command, value), default);
                return $"Backup made and checked: {path}\n{Describe(made)}\nThe key file is not in it. Keep a copy of it in another place: {keyFile}";
            case Verify:
                return $"The backup is complete and unchanged.\n{Describe(await services.GetRequiredService<BackupService>().VerifyAsync(Needed(command, value), default))}";
            case Restore:
                return $"Restored.\n{Describe(await services.GetRequiredService<BackupService>().RestoreAsync(Needed(command, value), connection, default))}";
            case EncryptUploads:
                return $"Files encrypted: {await services.GetRequiredService<EncryptedFileStorage>().ReencryptAsync(includeClear: true, default)}";
            default:
                await app.Services.MigrateDatabaseAsync();
                var (version, files, secrets) = await services.GetRequiredService<KeyRotation>().RotateAsync(default);
                return $"New master key: version {version}. Encrypted again: {files} files, {secrets} two-factor secrets.\nCopy the key file again. Remove an old key only when no backup made with it is needed any more.";
        }
    }

    private static string Needed(string command, string? value) =>
        string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal) ? throw new InvalidOperationException($"{command} needs a path.") : value;

    private static string Describe(BackupManifest m) =>
        string.Create(CultureInfo.InvariantCulture, $"Made {m.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC, database version {m.DatabaseVersion}, {m.Files.Count} uploaded files.");
}
