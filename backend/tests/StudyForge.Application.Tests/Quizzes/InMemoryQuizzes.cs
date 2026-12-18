using StudyForge.Application.Quizzes;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Tests.Quizzes;

internal sealed class InMemoryQuizzes : InMemoryRepository<Quiz>, IQuizRepository
{
    public Task<Quiz?> FindWithQuestionsAsync(Guid id, CancellationToken cancellationToken) => FindByIdAsync(id, cancellationToken);

    public Task<IReadOnlyList<Quiz>> ListByDeckAsync(Guid deckId, Guid userId, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Quiz>>([.. Items
            .Where(q => q.DeckId == deckId && q.UserId == userId)
            .OrderByDescending(q => q.CreatedAt)
            .Take(limit)]);

    public Task<IReadOnlyList<Quiz>> ListFinishedWithCardAsync(Guid cardId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Quiz>>([.. Items
            .Where(q => q.Status is QuizStatus.Graded or QuizStatus.Abandoned && q.Questions.Any(x => x.CardId == cardId))]);

    public Task<Quiz?> FindOpenAsync(Guid deckId, Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(q => q.DeckId == deckId && q.UserId == userId && q.Status == QuizStatus.InProgress));
}
