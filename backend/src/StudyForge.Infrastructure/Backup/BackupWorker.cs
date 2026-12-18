using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StudyForge.Application.Abstractions;

namespace StudyForge.Infrastructure.Backup;

/// <summary>Makes a backup whenever the newest one is older than the interval, and deletes outdated ones afterwards.</summary>
/// <remarks>It looks at the files, not at a timer, so a computer that was switched off at night makes up for it at the next start.</remarks>
public sealed class BackupWorker(BackupService backups, BackupOptions options, IConfiguration configuration, IClock clock, ILogger<BackupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(10);
    private static readonly EventId Made = new(4001, "backup.made");
    private static readonly EventId Failed = new(4002, "backup.failed");
    private static readonly EventId Off = new(4003, "backup.off");

    /// <summary>Makes a backup if one is due.</summary>
    /// <returns>Whether one was made.</returns>
    public async Task<bool> RunOnceAsync(CancellationToken cancellationToken)
    {
        var folder = Path.GetFullPath(options.Folder!);
        if (BackupFolder.List(folder) is [var newest, ..] && clock.UtcNow - newest.MadeAt < TimeSpan.FromHours(options.IntervalHours))
        {
            return false;
        }

        var (path, manifest) = await backups.CreateAsync(configuration.GetConnectionString(DependencyInjection.ConnectionStringName)!, folder, cancellationToken);
        var outdated = BackupFolder.Outdated(BackupFolder.List(folder), options.KeepNewest, options.KeepWeeks);
        foreach (var file in outdated)
        {
            File.Delete(file);
        }

        logger.LogInformation(
            Made, "Backup {File} made and checked: {Files} uploaded files, {Bytes} bytes; {Deleted} outdated ones deleted",
            Path.GetFileName(path), manifest.Files.Count, new FileInfo(path).Length, outdated.Count);
        return true;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        if (!options.IsEnabled)
        {
            logger.LogWarning(Off, "Automatic backups are off. Set Backup:Folder to switch them on");
            return;
        }

        using var timer = new PeriodicTimer(LookEvery);
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(Failed, ex, "The backup failed; trying again in {Minutes} minutes", (int)LookEvery.TotalMinutes);
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }
}
