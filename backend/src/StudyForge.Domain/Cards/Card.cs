using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Cards;

/// <summary>
/// A flashcard in a deck. Concrete kinds (<see cref="BasicCard"/>, <see cref="ClozeCard"/>,
/// <see cref="MultipleChoiceCard"/>) define the content and how it is shown; this base class owns
/// the lifecycle shared by all kinds.
/// </summary>
/// <remarks>
/// <code>
/// Draft ─Accept→ New ─review→ Learning ─interval ≥ 21 d→ Mature
/// Draft ─Reject→ Rejected (final)                Mature ─lapse→ Learning
/// New | Learning | Mature ─Suspend→ Suspended ─Unsuspend→ previous state
/// </code>
/// Hand-written cards start as <see cref="CardStatus.New"/>, generated ones as <see cref="CardStatus.Draft"/>.
/// </remarks>
public abstract class Card : AuditableEntity
{
    /// <summary>Review interval (days) from which a card counts as <see cref="CardStatus.Mature"/>.</summary>
    public const int MatureIntervalDays = 21;

    /// <summary>Maximum length of <see cref="Explanation"/>.</summary>
    public const int ExplanationMaxLength = 1000;

    /// <summary>Used by EF Core when materialising a subclass.</summary>
    protected Card()
    {
    }

    /// <summary>Initialises the parts shared by every kind.</summary>
    protected Card(Guid deckId, CardOrigin origin, string? explanation, DateTimeOffset now)
    {
        if (deckId == Guid.Empty)
        {
            throw new ArgumentException("A card must belong to a deck.", nameof(deckId));
        }

        DeckId = deckId;
        Origin = origin;
        Status = origin == CardOrigin.Manual ? CardStatus.New : CardStatus.Draft;
        Explanation = Guard.OptionalText(explanation, "explanation", ExplanationMaxLength);
        MarkCreated(now);
    }

    /// <summary>Deck the card belongs to.</summary>
    public Guid DeckId { get; private set; }

    /// <summary>Source chunk of a generated card (set from the document pipeline).</summary>
    public Guid? ChunkId { get; private set; }

    /// <summary>What generated the card; <c>null</c> for hand-written cards. Kept for the whole life of the card.</summary>
    public GenerationProvider? Provider { get; private set; }

    /// <summary>AI model that wrote the card; <c>null</c> for hand-written and rule-based cards.</summary>
    public string? Model { get; private set; }

    /// <summary>
    /// Whether the card came from a file. <see cref="Origin"/>, <see cref="Provider"/> and <see cref="Model"/> are then only what the file
    /// says: anybody can write such a file, so they prove nothing.
    /// </summary>
    public bool IsImported { get; private set; }

    /// <summary>Kind of the card; fixed by the subclass.</summary>
    public abstract CardKind Kind { get; }

    /// <summary>Who produced the card.</summary>
    public CardOrigin Origin { get; private set; }

    /// <summary>Current lifecycle state.</summary>
    public CardStatus Status { get; private set; }

    /// <summary>State to return to on <see cref="Unsuspend"/>; set only while suspended.</summary>
    public CardStatus? StatusBeforeSuspension { get; private set; }

    /// <summary>Optional short explanation shown after answering.</summary>
    public string? Explanation { get; private set; }

    /// <summary>The question side as plain text.</summary>
    public abstract string Front { get; }

    /// <summary>The answer side as plain text.</summary>
    public abstract string Back { get; }

    /// <summary>Whether the card takes part in reviews (accepted and not suspended).</summary>
    public bool IsReviewable => Status is CardStatus.New or CardStatus.Learning or CardStatus.Mature;

    /// <summary>Whether the student accepted the card, so it is part of the deck's content (drafts and rejected cards are not).</summary>
    public bool IsAccepted => Status is not (CardStatus.Draft or CardStatus.Rejected);

    /// <summary>Makes a quiz question: a copy of the current content in the form that suits this kind of card.</summary>
    /// <param name="random">Randomness for shuffling, where the kind needs it.</param>
    public abstract QuizQuestion CreateQuizQuestion(Random random);

    /// <summary>
    /// Copies the card into another deck as a <see cref="CardStatus.New"/> card. Content and authorship (hand, rules, AI model)
    /// are copied; learning progress and the link to the lecture text are not.
    /// </summary>
    /// <exception cref="InvalidStateTransitionException">The card is a draft or rejected.</exception>
    public Card CopyTo(Guid deckId, DateTimeOffset now)
    {
        if (!IsAccepted)
        {
            throw new InvalidStateTransitionException(nameof(Card), Status.ToString(), nameof(CopyTo));
        }

        var copy = CopyContent(deckId, now);
        copy.Status = CardStatus.New;
        copy.Provider = Provider;
        copy.Model = Model;
        copy.IsImported = IsImported;
        return copy;
    }

    /// <summary>Records where a generated card comes from; called once, right after it is created.</summary>
    /// <param name="provider">What wrote the card.</param>
    /// <param name="model">AI model, if any.</param>
    /// <param name="chunkId">Source chunk.</param>
    /// <exception cref="InvalidStateTransitionException">The card is not a draft, or its source is already recorded.</exception>
    public void SetSource(GenerationProvider provider, string? model, Guid? chunkId)
    {
        if (Status != CardStatus.Draft || Provider is not null)
        {
            throw new InvalidStateTransitionException(nameof(Card), Status.ToString(), nameof(SetSource));
        }

        if (Origin != (provider == GenerationProvider.RuleBased ? CardOrigin.Rule : CardOrigin.Ai))
        {
            throw new ArgumentException($"A card of origin {Origin} cannot come from {provider}.", nameof(provider));
        }

        Provider = provider;
        Model = Guard.OptionalText(model, "model", GenerationJob.ModelMaxLength);
        ChunkId = chunkId;
    }

    /// <summary>Notes that the card and everything it says about its origin was read from a file.</summary>
    public void MarkImported() => IsImported = true;

    /// <summary>Accepts a draft: <c>Draft → New</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is not a draft.</exception>
    public void Accept(DateTimeOffset now) => MoveTo(CardStatus.New, now, nameof(Accept), CardStatus.Draft);

    /// <summary>Rejects a draft: <c>Draft → Rejected</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is not a draft.</exception>
    public void Reject(DateTimeOffset now) => MoveTo(CardStatus.Rejected, now, nameof(Reject), CardStatus.Draft);

    /// <summary>Excludes a reviewable card from reviews, remembering its state.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is a draft, rejected or already suspended.</exception>
    public void Suspend(DateTimeOffset now)
    {
        var previous = Status;
        MoveTo(CardStatus.Suspended, now, nameof(Suspend), CardStatus.New, CardStatus.Learning, CardStatus.Mature);
        StatusBeforeSuspension = previous;
    }

    /// <summary>Returns a suspended card to the state it had before.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is not suspended.</exception>
    public void Unsuspend(DateTimeOffset now)
    {
        MoveTo(StatusBeforeSuspension ?? CardStatus.New, now, nameof(Unsuspend), CardStatus.Suspended);
        StatusBeforeSuspension = null;
    }

    /// <summary>
    /// Applies the result of a review: the card is <see cref="CardStatus.Learning"/> after a lapse or
    /// while the interval is short, and <see cref="CardStatus.Mature"/> from <see cref="MatureIntervalDays"/> on.
    /// </summary>
    /// <param name="newIntervalDays">Interval chosen by the scheduler.</param>
    /// <param name="lapsed">Whether the student failed to recall the card.</param>
    /// <param name="now">Current time (UTC).</param>
    /// <exception cref="InvalidStateTransitionException">The card is not reviewable.</exception>
    public void RecordReview(int newIntervalDays, bool lapsed, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(newIntervalDays);
        var target = !lapsed && newIntervalDays >= MatureIntervalDays ? CardStatus.Mature : CardStatus.Learning;
        MoveTo(target, now, nameof(RecordReview), CardStatus.New, CardStatus.Learning, CardStatus.Mature);
    }

    /// <summary>Creates a card of the same kind with the same content and <see cref="Origin"/>.</summary>
    protected abstract Card CopyContent(Guid deckId, DateTimeOffset now);

    /// <summary>Changes the explanation; content changes are made by the subclass methods.</summary>
    protected void SetExplanation(string? explanation) =>
        Explanation = Guard.OptionalText(explanation, "explanation", ExplanationMaxLength);

    /// <summary>Guards content edits: rejected cards are final and cannot be edited.</summary>
    /// <exception cref="InvalidStateTransitionException">The card is rejected.</exception>
    protected void EnsureEditable(string action)
    {
        if (Status == CardStatus.Rejected)
        {
            throw new InvalidStateTransitionException(nameof(Card), Status.ToString(), action);
        }
    }

    /// <summary>Marks a content edit.</summary>
    protected void MarkEdited(DateTimeOffset now) => Touch(now);

    private void MoveTo(CardStatus target, DateTimeOffset now, string action, params CardStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
        {
            throw new InvalidStateTransitionException(nameof(Card), Status.ToString(), action);
        }

        Status = target;
        Touch(now);
    }
}
