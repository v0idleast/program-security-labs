namespace StudyForge.Domain.Cards;

/// <summary>The kind of a card, one per concrete <see cref="Card"/> subclass.</summary>
public enum CardKind
{
    /// <summary>Question and free-text answer (<see cref="BasicCard"/>).</summary>
    Basic,

    /// <summary>Text with fill-the-gap deletions (<see cref="ClozeCard"/>).</summary>
    Cloze,

    /// <summary>Question with several options, one correct (<see cref="MultipleChoiceCard"/>).</summary>
    MultipleChoice,
}
