using StudyForge.Application.Abstractions;
using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Reviews;

/// <summary>Persistence port for <see cref="ReviewState"/> and the review-queue queries.</summary>
/// <remarks>
/// Both queue queries return only <b>reviewable</b> cards (status New, Learning or Mature — never
/// Draft, Rejected or Suspended) from <b>active</b> (not archived) decks owned by <c>ownerId</c>.
/// <see cref="IRepository{T}.SaveChangesAsync"/> reports a review that another request has already
/// saved as <see cref="Exceptions.ConflictException"/>.
/// </remarks>
public interface IReviewStateRepository : IRepository<ReviewState>
{
    /// <summary>Returns the review state of a card, or <c>null</c> if it was never reviewed.</summary>
    Task<ReviewState?> FindByCardIdAsync(Guid cardId, CancellationToken cancellationToken);

    /// <summary>Review states of all cards of a deck that were reviewed at least once.</summary>
    Task<IReadOnlyList<ReviewState>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken);

    /// <summary>
    /// Already-learnt cards whose due date is before <paramref name="dueBefore"/>, most overdue first,
    /// at most <paramref name="limit"/>.
    /// </summary>
    Task<IReadOnlyList<ReviewCandidate>> ListDueAsync(
        Guid ownerId, Guid? deckId, DateTimeOffset dueBefore, int limit, CancellationToken cancellationToken);

    /// <summary>Never-reviewed cards, oldest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<ReviewCandidate>> ListNewAsync(Guid ownerId, Guid? deckId, int limit, CancellationToken cancellationToken);
}
