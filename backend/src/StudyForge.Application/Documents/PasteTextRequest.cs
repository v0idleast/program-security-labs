using System.ComponentModel.DataAnnotations;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Documents;

/// <summary>Lecture text pasted into a deck instead of uploading a file.</summary>
/// <param name="Title">Name shown in the materials list (optional, up to 255 characters).</param>
/// <param name="Text">The text, 20–200 000 characters.</param>
public sealed record PasteTextRequest(
    [StringLength(Document.FileNameMaxLength)] string? Title,
    [Required, StringLength(PasteTextRequest.MaxLength, MinimumLength = PasteTextRequest.MinLength)] string Text)
{
    /// <summary>Shortest accepted text.</summary>
    public const int MinLength = 20;

    /// <summary>Longest accepted text.</summary>
    public const int MaxLength = 200_000;
}
