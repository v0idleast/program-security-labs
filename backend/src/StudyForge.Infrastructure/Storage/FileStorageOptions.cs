namespace StudyForge.Infrastructure.Storage;

/// <summary>Settings of <see cref="LocalFileStorage"/>; bound from the <c>Storage</c> configuration section.</summary>
public sealed class FileStorageOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Storage";

    /// <summary>Folder for uploaded files; a relative path is resolved against the API's content root.</summary>
    public string RootPath { get; set; } = "uploads";
}
