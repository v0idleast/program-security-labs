using StudyForge.Application.Abstractions;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.Decks;

/// <summary>Persistence port for <see cref="Deck"/>.</summary>
public interface IDeckRepository : IRepository<Deck>
{
    /// <summary>Returns the owner's decks that are archived (<paramref name="archived"/> = true) or active.</summary>
    Task<IReadOnlyList<Deck>> ListByOwnerAsync(Guid ownerId, bool archived, CancellationToken cancellationToken);

    /// <summary>The student's copy of a shared deck, if there is one.</summary>
    Task<Deck?> FindCopyAsync(Guid ownerId, Guid sourceDeckId, CancellationToken cancellationToken);

    /// <summary>Number of groups each deck is shared with. Decks that are not shared are missing from the result.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountSharesAsync(IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a deck with its cards, materials, shares, unfinished quizzes and the questions of finished ones (copies of its cards). Review
    /// logs and graded quizzes lose their link to it. Happens, with everything noted before (audit), in one transaction in which nothing else
    /// can be saved.
    /// </summary>
    /// <exception cref="Exceptions.ConflictException">The deck has just been deleted by another request.</exception>
    Task DeleteAsync(Deck deck, CancellationToken cancellationToken);
}
