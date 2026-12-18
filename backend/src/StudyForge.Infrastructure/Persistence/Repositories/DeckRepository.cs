using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Groups;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class DeckRepository(StudyForgeDbContext db) : EfRepository<Deck>(db), IDeckRepository
{
    private const int SqliteUniqueConstraint = 2067;
    private const int SqliteForeignKeyConstraint = 787;

    public async Task<IReadOnlyList<Deck>> ListByOwnerAsync(Guid ownerId, bool archived, CancellationToken cancellationToken) =>
        await Set.Where(d => d.OwnerId == ownerId && d.IsArchived == archived).ToListAsync(cancellationToken);

    public Task<Deck?> FindCopyAsync(Guid ownerId, Guid sourceDeckId, CancellationToken cancellationToken) =>
        Set.SingleOrDefaultAsync(d => d.OwnerId == ownerId && d.SourceDeckId == sourceDeckId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CountSharesAsync(IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken) =>
        await Db.SharedDecks
            .Where(s => deckIds.Contains(s.DeckId))
            .GroupBy(s => s.DeckId)
            .Select(g => new { DeckId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.DeckId, g => g.Count, cancellationToken);

    public async Task DeleteAsync(Deck deck, CancellationToken cancellationToken)
    {
        // "Serializable" makes SQLite take the write lock now, so no quiz can be started or submitted in between.
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await Db.QuizQuestions.Where(x => Db.Quizzes.Any(q => q.Id == x.QuizId && q.DeckId == deck.Id)).ExecuteDeleteAsync(cancellationToken);
        await Db.Quizzes.Where(q => q.DeckId == deck.Id && q.Status != QuizStatus.Graded).ExecuteDeleteAsync(cancellationToken);
        Set.Remove(deck);
        await SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            Db.ChangeTracker.Clear();
            throw new ConflictException("The deck has just been deleted.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueConstraint or SqliteForeignKeyConstraint } sqlite)
        {
            // A shared deck was copied twice at once, or the original (or the deck cards are imported into) was deleted meanwhile.
            Db.ChangeTracker.Clear();
            throw new ConflictException(sqlite.SqliteExtendedErrorCode == SqliteUniqueConstraint
                ? SharedDeckService.AlreadyCopiedMessage
                : "The deck has just been deleted.");
        }
    }
}
