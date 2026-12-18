using StudyForge.Application.Abstractions;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Quizzes;

/// <summary>Persistence port for <see cref="Quiz"/>.</summary>
/// <remarks>
/// <see cref="IRepository{T}.SaveChangesAsync"/> reports a quiz that another request changed first, or a second open
/// quiz of the same deck, as <see cref="Exceptions.ConflictException"/>.
/// </remarks>
public interface IQuizRepository : IRepository<Quiz>
{
    /// <summary>Returns a quiz with its questions, or <c>null</c>. Does not check ownership.</summary>
    Task<Quiz?> FindWithQuestionsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The student's quizzes of a deck without their questions, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<Quiz>> ListByDeckAsync(Guid deckId, Guid userId, int limit, CancellationToken cancellationToken);

    /// <summary>Finished quizzes that contain a copy of a card, each with only that question.</summary>
    Task<IReadOnlyList<Quiz>> ListFinishedWithCardAsync(Guid cardId, CancellationToken cancellationToken);

    /// <summary>The student's quiz of a deck that is in progress (perhaps expired), with its questions.</summary>
    Task<Quiz?> FindOpenAsync(Guid deckId, Guid userId, CancellationToken cancellationToken);
}
