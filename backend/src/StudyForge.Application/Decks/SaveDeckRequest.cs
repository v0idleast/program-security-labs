using System.ComponentModel.DataAnnotations;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.Decks;

/// <summary>Values of a deck when it is created or edited.</summary>
/// <param name="Title">Deck name, 1–100 characters.</param>
/// <param name="Subject">Optional course or subject, up to 100 characters.</param>
/// <param name="Tags">Up to 10 tags of up to 30 characters; stored in lower case without duplicates.</param>
public sealed record SaveDeckRequest(
    [Required, StringLength(Deck.TitleMaxLength)] string Title,
    [StringLength(Deck.SubjectMaxLength)] string? Subject,
    IReadOnlyList<string>? Tags);
