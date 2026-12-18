namespace StudyForge.Application.ImportExport;

/// <summary>A file ready for download.</summary>
/// <param name="FileName">Suggested name.</param>
/// <param name="ContentType">Media type.</param>
/// <param name="Content">Bytes.</param>
public sealed record ExportedFile(string FileName, string ContentType, byte[] Content);
