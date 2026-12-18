using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Decks;

/// <summary>
/// A named collection of cards that belongs to one student. Decks can be archived: an archived deck
/// keeps its cards but is read-only until it is restored.
/// </summary>
/// <remarks>States: <c>Active ⇄ Archived</c>.</remarks>
public sealed class Deck : AuditableEntity
{
    /// <summary>Maximum length of <see cref="Title"/>.</summary>
    public const int TitleMaxLength = 100;

    /// <summary>Maximum length of <see cref="Subject"/>.</summary>
    public const int SubjectMaxLength = 100;

    /// <summary>Maximum number of tags on a deck.</summary>
    public const int MaxTags = 10;

    /// <summary>Maximum length of one tag.</summary>
    public const int TagMaxLength = 30;

    private List<string> _tags = [];

    private Deck()
    {
        Title = string.Empty;
    }

    /// <summary>Owner of the deck; only the owner can change or study it. Others can at most look at it in a study group.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Deck name shown in lists.</summary>
    public string Title { get; private set; }

    /// <summary>Course or subject the deck belongs to (optional).</summary>
    public string? Subject { get; private set; }

    /// <summary>Lower-case, distinct tags in the order they were given.</summary>
    public IReadOnlyList<string> Tags => _tags;

    /// <summary>Whether the deck is archived (read-only, hidden from the default list).</summary>
    public bool IsArchived { get; private set; }

    /// <summary>Whether the deck was copied from another student's shared deck.</summary>
    public bool IsCopy { get; private set; }

    /// <summary>The shared deck this one was copied from; <c>null</c> for own decks and once the original is deleted.</summary>
    public Guid? SourceDeckId { get; private set; }

    /// <summary>Creates an active deck.</summary>
    /// <exception cref="DomainValidationException">Title, subject or tags break a rule.</exception>
    public static Deck Create(Guid ownerId, string title, string? subject, IEnumerable<string>? tags, DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("A deck must have an owner.", nameof(ownerId));
        }

        var deck = new Deck { OwnerId = ownerId };
        deck.SetDetails(title, subject, tags);
        deck.MarkCreated(now);
        return deck;
    }

    /// <summary>Whether <paramref name="userId"/> owns this deck.</summary>
    public bool IsOwnedBy(Guid userId) => OwnerId == userId;

    /// <summary>Creates an active copy of the deck (without its cards) for another student.</summary>
    public Deck CopyFor(Guid ownerId, DateTimeOffset now)
    {
        var copy = Create(ownerId, Title, Subject, Tags, now);
        copy.IsCopy = true;
        copy.SourceDeckId = Id;
        return copy;
    }

    /// <summary>Changes title, subject and tags.</summary>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="DomainValidationException">A value breaks a rule.</exception>
    public void UpdateDetails(string title, string? subject, IEnumerable<string>? tags, DateTimeOffset now)
    {
        EnsureActive(nameof(UpdateDetails));
        SetDetails(title, subject, tags);
        Touch(now);
    }

    /// <summary>Moves the deck to the archive.</summary>
    /// <exception cref="InvalidStateTransitionException">The deck is already archived.</exception>
    public void Archive(DateTimeOffset now)
    {
        EnsureActive(nameof(Archive));
        IsArchived = true;
        Touch(now);
    }

    /// <summary>Restores an archived deck.</summary>
    /// <exception cref="InvalidStateTransitionException">The deck is not archived.</exception>
    public void Unarchive(DateTimeOffset now)
    {
        if (!IsArchived)
        {
            throw new InvalidStateTransitionException(nameof(Deck), "Active", nameof(Unarchive));
        }

        IsArchived = false;
        Touch(now);
    }

    /// <summary>Guards every change to the deck's cards: archived decks are read-only.</summary>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    public void EnsureCardsCanBeChanged() => EnsureActive("ChangeCards");

    /// <summary>Guards adding, retrying and deleting study materials: archived decks are read-only.</summary>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    public void EnsureMaterialsCanBeChanged() => EnsureActive("ChangeMaterials");

    private void EnsureActive(string action)
    {
        if (IsArchived)
        {
            throw new InvalidStateTransitionException(nameof(Deck), "Archived", action);
        }
    }

    private void SetDetails(string title, string? subject, IEnumerable<string>? tags)
    {
        Title = Guard.RequiredText(title, "title", TitleMaxLength);
        Subject = Guard.OptionalText(subject, "subject", SubjectMaxLength);
        _tags = NormalizeTags(tags);
    }

    private static List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        var result = new List<string>();
        foreach (var raw in tags ?? [])
        {
            var tag = Guard.OptionalText(raw, "tags", TagMaxLength)?.ToLowerInvariant();
            if (tag is not null && !result.Contains(tag))
            {
                result.Add(tag);
            }
        }

        return result.Count <= MaxTags
            ? result
            : throw new DomainValidationException("tags", $"Use at most {MaxTags} tags.");
    }
}
