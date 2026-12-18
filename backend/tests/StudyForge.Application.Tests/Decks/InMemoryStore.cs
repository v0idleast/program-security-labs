using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Common;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.Tests.Decks;

internal sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow { get; set; } = now;
}

internal sealed class TestUser(Guid id) : ICurrentUser
{
    public Guid Id { get; set; } = id;

    public bool IsAuthenticated => true;

    public Guid UserId => Id;
}

internal abstract class InMemoryRepository<T> : IRepository<T>
    where T : Entity
{
    public List<T> Items { get; } = [];

    public int Saves { get; private set; }

    public void Add(T entity) => Items.Add(entity);

    public void Remove(T entity) => Items.Remove(entity);

    public Task<T?> FindByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(e => e.Id == id));

    public virtual Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        Saves++;
        return Task.CompletedTask;
    }
}

internal sealed class InMemoryDecks : InMemoryRepository<Deck>, IDeckRepository
{
    public Task<IReadOnlyList<Deck>> ListByOwnerAsync(Guid ownerId, bool archived, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Deck>>([.. Items.Where(d => d.OwnerId == ownerId && d.IsArchived == archived)]);

    public Task DeleteAsync(Deck deck, CancellationToken cancellationToken)
    {
        Remove(deck);
        return SaveChangesAsync(cancellationToken);
    }

    /// <summary>Number of groups per shared deck.</summary>
    public Dictionary<Guid, int> Shares { get; } = [];

    public Task<Deck?> FindCopyAsync(Guid ownerId, Guid sourceDeckId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(d => d.OwnerId == ownerId && d.SourceDeckId == sourceDeckId));

    public Task<IReadOnlyDictionary<Guid, int>> CountSharesAsync(IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(Shares.Where(s => deckIds.Contains(s.Key)).ToDictionary());
}

internal sealed class InMemoryCards : InMemoryRepository<Card>, ICardRepository
{
    public Task<IReadOnlyList<Card>> ListByDeckAsync(Guid deckId, CardStatus? status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Card>>([.. Items.Where(c => c.DeckId == deckId && (status is null || c.Status == status))]);

    public Task<IReadOnlyList<Card>> ListByIdsInDeckAsync(Guid deckId, IReadOnlyCollection<Guid> cardIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Card>>([.. Items.Where(c => c.DeckId == deckId && cardIds.Contains(c.Id))]);

    /// <summary>Source chunks by document, for <see cref="AnyFromDocumentAsync"/>.</summary>
    public Func<Guid, IEnumerable<Guid>> ChunksOf { get; set; } = _ => [];

    public Task<bool> AnyFromDocumentAsync(Guid documentId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.Any(c => c.ChunkId is { } id && ChunksOf(documentId).Contains(id)));

    public Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>>> CountByStatusAsync(
        IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>>>(Items
            .Where(c => deckIds.Contains(c.DeckId))
            .GroupBy(c => c.DeckId)
            .ToDictionary(g => g.Key, g => (IReadOnlyDictionary<CardStatus, int>)g.GroupBy(c => c.Status).ToDictionary(s => s.Key, s => s.Count())));
}
