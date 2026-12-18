using StudyForge.Application.Reviews;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Tests.Reviews;

/// <summary>In-memory review states with the same queue rules as the EF repository.</summary>
internal sealed class InMemoryReviewStates(InMemoryCards cards, InMemoryDecks decks) : InMemoryRepository<ReviewState>, IReviewStateRepository
{
    public Task<ReviewState?> FindByCardIdAsync(Guid cardId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(s => s.CardId == cardId));

    public Task<IReadOnlyList<ReviewState>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReviewState>>([.. Items.Where(s => cards.Items.Any(c => c.Id == s.CardId && c.DeckId == deckId))]);

    public Task<IReadOnlyList<ReviewCandidate>> ListDueAsync(
        Guid ownerId, Guid? deckId, DateTimeOffset dueBefore, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReviewCandidate>>([.. Candidates(ownerId, deckId)
            .Where(c => c.Card.Status is CardStatus.Learning or CardStatus.Mature)
            .Select(c => c with { State = Items.Single(s => s.CardId == c.Card.Id) })
            .Where(c => c.State!.DueAt < dueBefore)
            .OrderBy(c => c.State!.DueAt)
            .Take(limit)]);

    public Task<IReadOnlyList<ReviewCandidate>> ListNewAsync(Guid ownerId, Guid? deckId, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ReviewCandidate>>([.. Candidates(ownerId, deckId)
            .Where(c => c.Card.Status == CardStatus.New)
            .OrderBy(c => c.Card.CreatedAt)
            .Take(limit)]);

    private IEnumerable<ReviewCandidate> Candidates(Guid ownerId, Guid? deckId) =>
        from card in cards.Items
        join deck in decks.Items on card.DeckId equals deck.Id
        where deck.OwnerId == ownerId && !deck.IsArchived && (deckId == null || deck.Id == deckId)
        select new ReviewCandidate(card, deck, null);
}

internal sealed class InMemoryReviewLogs : InMemoryRepository<ReviewLog>, IReviewLogRepository
{
    public Task<int> CountNewCardsReviewedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Count(l => l.UserId == userId && l.WasNew && l.ReviewedAt >= since));
}
