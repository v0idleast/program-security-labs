namespace StudyForge.Domain.Cards;

/// <summary>Lifecycle state of a card (see <see cref="Card"/> for the allowed transitions).</summary>
public enum CardStatus
{
    /// <summary>Generated and waiting for the student to accept or reject it; not reviewed.</summary>
    Draft,

    /// <summary>Accepted (or written by hand) but never reviewed.</summary>
    New,

    /// <summary>Being learnt: reviewed at least once, interval still short.</summary>
    Learning,

    /// <summary>Well known: review interval of at least <see cref="Card.MatureIntervalDays"/> days.</summary>
    Mature,

    /// <summary>Temporarily excluded from reviews; remembers the state to return to.</summary>
    Suspended,

    /// <summary>A draft the student threw away. Final state.</summary>
    Rejected,
}
