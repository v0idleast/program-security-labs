using StudyForge.Application.Documents;

namespace StudyForge.Application.ImportExport;

/// <summary>A file to import.</summary>
/// <param name="File">Uploaded file; its extension decides the format.</param>
/// <param name="DeckId">Own deck to add the cards to; <c>null</c> creates a new one.</param>
/// <param name="Title">Title of the new deck; <c>null</c> = from the file.</param>
/// <param name="DryRun">Only check the file and save nothing.</param>
public sealed record ImportRequest(UploadedFile File, Guid? DeckId, string? Title, bool DryRun);
