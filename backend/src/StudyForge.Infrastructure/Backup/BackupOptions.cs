namespace StudyForge.Infrastructure.Backup;

/// <summary>Settings of automatic backups; bound from the <c>Backup</c> configuration section.</summary>
public sealed class BackupOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Backup";

    /// <summary>Folder for automatic backups. Empty switches them off.</summary>
    public string? Folder { get; set; }

    /// <summary>Hours between two backups; also the most work that can be lost (RPO).</summary>
    public int IntervalHours { get; set; } = 24;

    /// <summary>Newest backups that are kept.</summary>
    public int KeepNewest { get; set; } = 7;

    /// <summary>Besides them, the newest backup of so many earlier weeks.</summary>
    public int KeepWeeks { get; set; } = 4;

    /// <summary>Whether automatic backups are switched on.</summary>
    public bool IsEnabled => !string.IsNullOrWhiteSpace(Folder);

    /// <summary>Whether the values can be used.</summary>
    public bool IsValid() => IntervalHours >= 1 && KeepNewest >= 1 && KeepWeeks >= 0;
}
