using StudyForge.Domain.Common;

namespace StudyForge.Domain.Groups;

/// <summary>A deck its owner has shared with a <see cref="StudyGroup"/>; changed only through the group.</summary>
public sealed class SharedDeck : Entity
{
    private SharedDeck()
    {
    }

    internal SharedDeck(Guid groupId, Guid deckId, Guid ownerId, DateTimeOffset now)
    {
        GroupId = groupId;
        DeckId = deckId;
        OwnerId = ownerId;
        SharedAt = now;
    }

    /// <summary>The group.</summary>
    public Guid GroupId { get; private set; }

    /// <summary>The deck.</summary>
    public Guid DeckId { get; private set; }

    /// <summary>Owner of the deck, always a member of the group.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>When it was shared (UTC).</summary>
    public DateTimeOffset SharedAt { get; private set; }
}
