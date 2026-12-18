using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Reviews;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class ReviewStateRepository(StudyForgeDbContext db) : EfRepository<ReviewState>(db), IReviewStateRepository
{
    public Task<ReviewState?> FindByCardIdAsync(Guid cardId, CancellationToken cancellationToken) =>
        Set.SingleOrDefaultAsync(s => s.CardId == cardId, cancellationToken);

    public async Task<IReadOnlyList<ReviewState>> ListByDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        await Set.Where(s => Db.Cards.Any(c => c.Id == s.CardId && c.DeckId == deckId)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ReviewCandidate>> ListDueAsync(
        Guid ownerId, Guid? deckId, DateTimeOffset dueBefore, int limit, CancellationToken cancellationToken)
    {
        var rows = await (
                from state in Set
                join card in Db.Cards on state.CardId equals card.Id
                join deck in Db.Decks on card.DeckId equals deck.Id
                where deck.OwnerId == ownerId && !deck.IsArchived && (deckId == null || deck.Id == deckId)
                      && (card.Status == CardStatus.Learning || card.Status == CardStatus.Mature)
                      && state.DueAt < dueBefore
                orderby state.DueAt
                select new { card, deck, state })
            .Take(limit)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new ReviewCandidate(r.card, r.deck, r.state))];
    }

    public async Task<IReadOnlyList<ReviewCandidate>> ListNewAsync(Guid ownerId, Guid? deckId, int limit, CancellationToken cancellationToken)
    {
        // A card is New exactly until its first review, so no review state exists for these cards.
        // Ordered in memory, because SQLite cannot ORDER BY a DateTimeOffset column; only ids and dates, as there may be thousands.
        var waiting = await (
                from card in Db.Cards
                join deck in Db.Decks on card.DeckId equals deck.Id
                where deck.OwnerId == ownerId && !deck.IsArchived && (deckId == null || deck.Id == deckId)
                      && card.Status == CardStatus.New
                select new { card.Id, card.CreatedAt })
            .ToListAsync(cancellationToken);
        var ids = waiting.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Take(limit).Select(c => c.Id).ToList();

        var rows = await (
                from card in Db.Cards
                join deck in Db.Decks on card.DeckId equals deck.Id
                where ids.Contains(card.Id)
                select new { card, deck })
            .ToDictionaryAsync(r => r.card.Id, cancellationToken);
        return [.. ids.Where(rows.ContainsKey).Select(id => new ReviewCandidate(rows[id].card, rows[id].deck, null))];
    }

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.Entries.Any(e => e.Entity is ReviewState))
        {
            // Another request reviewed the same card first (version changed, or the first-review row already exists).
            throw new ConflictException("This card has just been reviewed in another request. Reload the review queue.");
        }
    }
}
