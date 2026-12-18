using StudyForge.Domain.Common;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Groups;

/// <summary>
/// Students who share decks with each other. The group is the only place where memberships and shares change, so
/// every rule and permission is checked here.
/// </summary>
/// <remarks>
/// Outsiders get <see cref="EntityNotFoundException"/> (the group looks non-existent); members without the needed
/// role get <see cref="AccessDeniedException"/>. Every change raises <see cref="Version"/>, so of two simultaneous
/// changes the second must look at the group again.
/// </remarks>
public sealed class StudyGroup : AuditableEntity
{
    /// <summary>Maximum length of <see cref="Name"/>.</summary>
    public const int NameMaxLength = 60;

    /// <summary>Most members, including the owner.</summary>
    public const int MaxMembers = 50;

    private readonly List<GroupMember> _members = [];
    private readonly List<SharedDeck> _sharedDecks = [];

    private StudyGroup()
    {
        Name = string.Empty;
        JoinCode = string.Empty;
    }

    /// <summary>Name shown to members.</summary>
    public string Name { get; private set; }

    /// <summary>Student who created the group.</summary>
    public Guid OwnerId { get; private set; }

    /// <summary>Secret that lets a student join; known to the owner, who passes it on.</summary>
    public string JoinCode { get; private set; }

    /// <summary>Concurrency token, raised by every change of the group, its members or its shares.</summary>
    public int Version { get; private set; }

    /// <summary>All members including the owner.</summary>
    public IReadOnlyList<GroupMember> Members => _members;

    /// <summary>Decks shared with the group.</summary>
    public IReadOnlyList<SharedDeck> SharedDecks => _sharedDecks;

    /// <summary>Creates a group whose only member is its owner.</summary>
    /// <exception cref="DomainValidationException">The name is empty or too long.</exception>
    public static StudyGroup Create(Guid ownerId, string name, DateTimeOffset now)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("A group must have an owner.", nameof(ownerId));
        }

        var group = new StudyGroup
        {
            OwnerId = ownerId,
            Name = ValidName(name),
            JoinCode = Groups.JoinCode.Generate(),
        };
        group._members.Add(new GroupMember(group.Id, ownerId, now));
        group.MarkCreated(now);
        return group;
    }

    /// <summary>Role of a student; <c>null</c> for outsiders.</summary>
    public GroupRole? RoleOf(Guid userId)
    {
        if (!_members.Exists(m => m.UserId == userId))
        {
            return null;
        }

        return userId == OwnerId ? GroupRole.Owner : GroupRole.Member;
    }

    /// <summary>Lets only members pass and returns their role.</summary>
    /// <exception cref="EntityNotFoundException">The student is not a member.</exception>
    public GroupRole EnsureMember(Guid userId) => RoleOf(userId) ?? throw new EntityNotFoundException("Group", Id);

    /// <summary>Lets only the owner pass.</summary>
    /// <exception cref="EntityNotFoundException">The student is not a member.</exception>
    /// <exception cref="AccessDeniedException">The student is an ordinary member.</exception>
    public void EnsureOwner(Guid userId)
    {
        if (EnsureMember(userId) != GroupRole.Owner)
        {
            throw new AccessDeniedException("Only the group owner can do this.");
        }
    }

    /// <summary>Changes the name (owner only).</summary>
    /// <exception cref="DomainValidationException">The name is empty or too long.</exception>
    public void Rename(Guid actorId, string name, DateTimeOffset now)
    {
        EnsureOwner(actorId);
        Name = ValidName(name);
        Changed(now);
    }

    /// <summary>Makes the current join code useless and creates another one (owner only).</summary>
    public void ReplaceJoinCode(Guid actorId, DateTimeOffset now)
    {
        EnsureOwner(actorId);
        JoinCode = Groups.JoinCode.Generate();
        Changed(now);
    }

    /// <summary>Adds a student who knows the join code.</summary>
    /// <exception cref="DomainConflictException">Already a member, or the group is full.</exception>
    public void Join(Guid userId, DateTimeOffset now)
    {
        if (RoleOf(userId) is not null)
        {
            throw new DomainConflictException("You are already a member of this group.");
        }

        if (_members.Count >= MaxMembers)
        {
            throw new DomainConflictException($"This group is full ({MaxMembers} members).");
        }

        _members.Add(new GroupMember(Id, userId, now));
        Changed(now);
    }

    /// <summary>A member leaves; the decks they shared with this group are no longer shared.</summary>
    /// <exception cref="EntityNotFoundException">Not a member.</exception>
    /// <exception cref="DomainConflictException">The owner cannot leave.</exception>
    public void Leave(Guid userId, DateTimeOffset now)
    {
        if (EnsureMember(userId) == GroupRole.Owner)
        {
            throw new DomainConflictException("The owner cannot leave the group. Delete it instead.");
        }

        Drop(userId, now);
    }

    /// <summary>
    /// The owner removes a member. The decks they shared are no longer shared, and the join code changes so that they
    /// cannot come back with the old one.
    /// </summary>
    /// <exception cref="EntityNotFoundException">The actor or <paramref name="userId"/> is not a member.</exception>
    /// <exception cref="AccessDeniedException">The actor is not the owner.</exception>
    /// <exception cref="DomainConflictException">The owner cannot be removed.</exception>
    public void RemoveMember(Guid actorId, Guid userId, DateTimeOffset now)
    {
        EnsureOwner(actorId);
        switch (RoleOf(userId))
        {
            case null:
                throw new EntityNotFoundException("Member", userId);
            case GroupRole.Owner:
                throw new DomainConflictException("The owner cannot be removed from the group.");
            default:
                JoinCode = Groups.JoinCode.Generate();
                Drop(userId, now);
                break;
        }
    }

    /// <summary>A member shares one of their own decks.</summary>
    /// <exception cref="EntityNotFoundException">Not a member, or not their deck.</exception>
    /// <exception cref="DomainConflictException">The deck is archived or already shared here.</exception>
    public void ShareDeck(Deck deck, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(deck);
        EnsureMember(actorId);
        if (!deck.IsOwnedBy(actorId))
        {
            throw new EntityNotFoundException(nameof(Deck), deck.Id);
        }

        if (deck.IsArchived)
        {
            throw new DomainConflictException("This deck is archived. Restore it to share it.");
        }

        if (_sharedDecks.Exists(s => s.DeckId == deck.Id))
        {
            throw new DomainConflictException("This deck is already shared with the group.");
        }

        _sharedDecks.Add(new SharedDeck(Id, deck.Id, actorId, now));
        Changed(now);
    }

    /// <summary>Ends sharing of a deck: by the deck's owner or the group owner. Copies made so far stay.</summary>
    /// <exception cref="EntityNotFoundException">Not a member, or the deck is not shared here.</exception>
    /// <exception cref="AccessDeniedException">It is someone else's deck and the actor is not the group owner.</exception>
    public void UnshareDeck(Guid deckId, Guid actorId, DateTimeOffset now)
    {
        var role = EnsureMember(actorId);
        var share = _sharedDecks.Find(s => s.DeckId == deckId) ?? throw new EntityNotFoundException(nameof(Deck), deckId);
        if (share.OwnerId != actorId && role != GroupRole.Owner)
        {
            throw new AccessDeniedException("Only the owner of the deck or of the group can stop sharing it.");
        }

        _sharedDecks.Remove(share);
        Changed(now);
    }

    private static string ValidName(string name) => Guard.RequiredText(name, "name", NameMaxLength);

    private void Drop(Guid userId, DateTimeOffset now)
    {
        _members.RemoveAll(m => m.UserId == userId);
        _sharedDecks.RemoveAll(s => s.OwnerId == userId);
        Changed(now);
    }

    private void Changed(DateTimeOffset now)
    {
        Version++;
        Touch(now);
    }
}
