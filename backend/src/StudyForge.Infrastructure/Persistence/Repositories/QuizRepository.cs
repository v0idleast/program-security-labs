using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Quizzes;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class QuizRepository(StudyForgeDbContext db) : EfRepository<Quiz>(db), IQuizRepository
{
    private const int SqliteConstraint = 19;

    public Task<Quiz?> FindWithQuestionsAsync(Guid id, CancellationToken cancellationToken) =>
        Set.Include(q => q.Questions).SingleOrDefaultAsync(q => q.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Quiz>> ListByDeckAsync(Guid deckId, Guid userId, int limit, CancellationToken cancellationToken) =>
        await Set
            .Where(q => q.DeckId == deckId && q.UserId == userId)
            .OrderByDescending(q => q.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Quiz>> ListFinishedWithCardAsync(Guid cardId, CancellationToken cancellationToken) =>
        await Set
            .Include(q => q.Questions.Where(x => x.CardId == cardId))
            .Where(q => q.Questions.Any(x => x.CardId == cardId) && (q.Status == QuizStatus.Graded || q.Status == QuizStatus.Abandoned))
            .ToListAsync(cancellationToken);

    public Task<Quiz?> FindOpenAsync(Guid deckId, Guid userId, CancellationToken cancellationToken) =>
        Set.Include(q => q.Questions).SingleOrDefaultAsync(q => q.DeckId == deckId && q.UserId == userId && q.Status == QuizStatus.InProgress, cancellationToken);

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // Two requests met: both started a quiz of the same deck, or both changed (submitted) the same quiz.
            var isNew = ex.Entries.Any(e => e.State == EntityState.Added);
            Db.ChangeTracker.Clear();
            throw new ConflictException(isNew ? QuizService.AlreadyOpenMessage : "This quiz was changed in another window at the same moment.");
        }
    }
}
