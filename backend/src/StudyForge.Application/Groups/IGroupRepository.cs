using StudyForge.Application.Abstractions;
using StudyForge.Domain.Groups;

namespace StudyForge.Application.Groups;

/// <summary>Persistence port for <see cref="StudyGroup"/> and the queries around it.</summary>
/// <remarks>
/// <see cref="IRepository{T}.SaveChangesAsync"/> throws <see cref="Exceptions.ConcurrentChangeException"/> when the group
/// changed since it was loaded; everything must then be loaded again.
/// </remarks>
public interface IGroupRepository : IRepository<StudyGroup>
{
    /// <summary>Loads a group with its members and shares, or <c>null</c>. Does not check membership.</summary>
    Task<StudyGroup?> FindWithContentsAsync(Guid groupId, CancellationToken cancellationToken);

    /// <summary>Loads the group with this join code, with members and shares.</summary>
    Task<StudyGroup?> FindByJoinCodeAsync(string joinCode, CancellationToken cancellationToken);

    /// <summary>The groups a student belongs to.</summary>
    Task<IReadOnlyList<GroupRow>> ListByMemberAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Display names of the members of a group, by user id.</summary>
    Task<IReadOnlyDictionary<Guid, string>> ListMemberNamesAsync(Guid groupId, CancellationToken cancellationToken);

    /// <summary>
    /// Shared decks of a group (or only <paramref name="deckId"/>) that a member can see: archived decks and decks of blocked accounts are
    /// visible to their owner only. Empty for outsiders.
    /// </summary>
    Task<IReadOnlyList<SharedDeckRow>> ListSharedDecksAsync(Guid groupId, Guid viewerId, Guid? deckId, CancellationToken cancellationToken);

    /// <summary>Whether a deck is shared with any group the student belongs to, by an account that is not blocked.</summary>
    Task<bool> IsSharedWithAsync(Guid deckId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Study data of the members who ever reviewed a card.</summary>
    Task<IReadOnlyList<MemberStudyRow>> ListStudyAsync(Guid groupId, DateOnly weekStart, CancellationToken cancellationToken);
}
