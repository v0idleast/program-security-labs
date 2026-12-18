using System.Globalization;
using Microsoft.Extensions.Options;
using StudyForge.Api.Logging;
using StudyForge.Application.Abstractions;
using StudyForge.Infrastructure.Backup;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Api.Monitoring;

/// <summary>Looks at the server, its log, the age of the newest backup and the free space of the disk.</summary>
public sealed class SystemMonitor(
    IConfiguration configuration, IOptions<FileLogOptions> log, BackupOptions backup, LocalFileStorage files, IHostEnvironment environment, IClock clock)
{
    /// <summary>Less free space than this is an alert.</summary>
    public const int MinFreeGigabytes = 5;

    /// <summary>Hours a backup may be late.</summary>
    public const int BackupDelayHours = 2;

    /// <summary>Returns everything that needs attention.</summary>
    public async Task<IReadOnlyList<Alert>> CheckAsync(CancellationToken cancellationToken)
    {
        var alerts = new List<Alert>();
        var address = configuration["Monitoring:HealthUrl"] ?? "http://localhost:5080/api/health";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var answer = await http.GetAsync(address, cancellationToken);
            if (!answer.IsSuccessStatusCode)
            {
                alerts.Add(new Alert("health", $"The server answers {(int)answer.StatusCode}"));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            alerts.Add(new Alert("health", $"The server does not answer at {address}"));
        }

        if (JsonFileLoggerProvider.FolderOf(log.Value, environment) is { } folder)
        {
            // Two files are enough for 15 minutes, also around midnight and a change of file.
            alerts.AddRange(LogMonitor.Check(JsonFileLoggerProvider.FilesIn(folder).TakeLast(2).SelectMany(ReadShared), clock.UtcNow));
        }

        if (!backup.IsEnabled)
        {
            alerts.Add(new Alert("backup", "Automatic backups are off (Backup:Folder)"));
        }
        else if (BackupFolder.List(backup.Folder!) is not [var newest, ..])
        {
            alerts.Add(new Alert("backup", "There is no backup"));
        }
        else if (clock.UtcNow - newest.MadeAt > TimeSpan.FromHours(backup.IntervalHours + BackupDelayHours))
        {
            alerts.Add(new Alert("backup", string.Create(CultureInfo.InvariantCulture, $"The newest backup is {(clock.UtcNow - newest.MadeAt).TotalHours:F0} hours old")));
        }

        var free = new DriveInfo(files.RootPath).AvailableFreeSpace / (1024L * 1024 * 1024);
        if (free < MinFreeGigabytes)
        {
            alerts.Add(new Alert("disk", $"Only {free} GB of the disk are free (limit {MinFreeGigabytes})"));
        }

        return alerts;
    }

    /// <summary>Reads a file that the server is writing to.</summary>
    private static IEnumerable<string> ReadShared(string path)
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }
}
