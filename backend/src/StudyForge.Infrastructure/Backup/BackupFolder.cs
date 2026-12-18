using System.Globalization;

namespace StudyForge.Infrastructure.Backup;

/// <summary>The backups in a folder, and which of them are not needed any more.</summary>
public static class BackupFolder
{
    private const string Prefix = "studyforge-";
    private const string TimeFormat = "yyyyMMdd'T'HHmmssfff";

    /// <summary>Name of a backup made at a moment.</summary>
    public static string NameFor(DateTimeOffset moment) => Prefix + moment.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture) + BackupService.Extension;

    /// <summary>Backups with the time in their name, newest first. Other files are not looked at.</summary>
    public static IReadOnlyList<(string Path, DateTimeOffset MadeAt)> List(string folder) => !Directory.Exists(folder)
        ? []
        : [.. Directory.EnumerateFiles(folder, Prefix + "*" + BackupService.Extension)
            .Select(f => (Path: f, IsBackup: DateTimeOffset.TryParseExact(
                Path.GetFileNameWithoutExtension(f)[Prefix.Length..], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var madeAt), MadeAt: madeAt))
            .Where(b => b.IsBackup)
            .Select(b => (b.Path, b.MadeAt))
            .OrderByDescending(b => b.MadeAt)];

    /// <summary>Chooses the backups to delete: all but the newest ones and the newest of each of the last weeks before them.</summary>
    /// <param name="backups">Backups, newest first.</param>
    /// <param name="keepNewest">How many of the newest are kept.</param>
    /// <param name="keepWeeks">For how many earlier weeks one is kept.</param>
    public static IReadOnlyList<string> Outdated(IReadOnlyList<(string Path, DateTimeOffset MadeAt)> backups, int keepNewest, int keepWeeks)
    {
        var earlier = backups.Skip(keepNewest).ToList();
        var weekly = earlier
            .GroupBy(b => (ISOWeek.GetYear(b.MadeAt.UtcDateTime), ISOWeek.GetWeekOfYear(b.MadeAt.UtcDateTime)))
            .Take(keepWeeks)
            .Select(g => g.First().Path)
            .ToHashSet();
        return [.. earlier.Where(b => !weekly.Contains(b.Path)).Select(b => b.Path)];
    }
}
