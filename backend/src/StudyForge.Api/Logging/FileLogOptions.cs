namespace StudyForge.Api.Logging;

/// <summary>Settings of the log files; bound from the <c>FileLog</c> configuration section.</summary>
public sealed class FileLogOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "FileLog";

    /// <summary>Folder of the files; relative to the content root. Empty switches the files off.</summary>
    public string? Folder { get; set; } = "logs";

    /// <summary>Files older than this are deleted.</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>A day's log continues in a new file beyond this size.</summary>
    public int MaxFileMegabytes { get; set; } = 20;

    /// <summary>Whether the values can be used.</summary>
    public bool IsValid() => RetentionDays >= 1 && MaxFileMegabytes >= 1;
}
