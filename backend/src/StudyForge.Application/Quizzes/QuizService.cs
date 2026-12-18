using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Quizzes;

/// <summary>
/// Practice-quiz use cases of the signed-in student: start, answer, submit, give up, history.
/// </summary>
/// <remarks>
/// <para>Right answers leave the server only after grading (see <see cref="QuizQuestionDto"/>).</para>
/// <para>A student has at most one open quiz per deck and can continue it for 24 hours. There is no background job:
/// an expired quiz is marked abandoned the next time it is looked at.</para>
/// <para>Deleting a card erases its copies in finished quizzes and deleting a deck erases all texts and unfinished quizzes; scores and
/// dates of finished ones always stay for the statistics.</para>
/// <para>Review history influences which cards are picked, but a quiz never changes it.</para>
/// </remarks>
public sealed class QuizService(
    IQuizRepository quizzes,
    ICardRepository cards,
    IDeckRepository decks,
    IReviewStateRepository reviewStates,
    QuizBuilder builder,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Quizzes shown in the history of a deck.</summary>
    public const int HistoryLimit = 50;

    /// <summary>Why a second quiz of the same deck is refused.</summary>
    public const string AlreadyOpenMessage = "You have an unfinished quiz in this deck. Continue it or give it up first.";

    /// <summary>Builds a quiz from the deck's accepted cards and starts it.</summary>
    /// <exception cref="DomainValidationException">The number of questions or the kinds are invalid.</exception>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="ConflictException">The deck is archived, has no suitable cards, or a quiz is already open.</exception>
    public async Task<QuizDto> CreateAsync(Guid deckId, CreateQuizRequest request, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedDeckAsync(deckId, cancellationToken);
        var kinds = ValidKinds(request);
        if (deck.IsArchived)
        {
            throw new ConflictException("This deck is archived. Restore it to take a quiz.");
        }

        var now = clock.UtcNow;
        if (await quizzes.FindOpenAsync(deck.Id, currentUser.UserId, cancellationToken) is { } open)
        {
            if (!open.IsExpired(now))
            {
                throw new ConflictException(AlreadyOpenMessage);
            }

            // Saved on its own, so the "one open quiz" index is free before the new quiz is inserted.
            open.Abandon(now);
            await quizzes.SaveChangesAsync(cancellationToken);
        }

        var questions = builder.Build(await CandidatesAsync(deck.Id, kinds, cancellationToken), request.Count);
        if (questions.Count == 0)
        {
            throw new ConflictException("This deck has no accepted cards of the chosen kinds. Add cards or accept drafts first.");
        }

        var quiz = Quiz.Create(deck.Id, currentUser.UserId, questions, now);
        quiz.Start(now);
        quizzes.Add(quiz);
        await quizzes.SaveChangesAsync(cancellationToken);
        return QuizDto.From(quiz, deck.Title);
    }

    /// <summary>Returns the caller's quizzes of a deck, newest first.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task<IReadOnlyList<QuizSummaryDto>> ListAsync(Guid deckId, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedDeckAsync(deckId, cancellationToken);
        var list = await quizzes.ListByDeckAsync(deck.Id, currentUser.UserId, HistoryLimit, cancellationToken);
        var now = clock.UtcNow;
        var expired = list.Where(q => q.IsExpired(now)).ToList();
        if (expired.Count > 0)
        {
            foreach (var quiz in expired)
            {
                await quizzes.FindWithQuestionsAsync(quiz.Id, cancellationToken); // abandoning also cleans up the questions
                quiz.Abandon(now);
            }

            await quizzes.SaveChangesAsync(cancellationToken);
        }

        return [.. list.Select(QuizSummaryDto.From)];
    }

    /// <summary>Returns a quiz to continue it or to look at its result.</summary>
    /// <exception cref="EntityNotFoundException">No such quiz of the caller.</exception>
    public async Task<QuizDto> GetAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var quiz = await GetOwnedAsync(quizId, cancellationToken);
        return await ToDtoAsync(quiz, cancellationToken);
    }

    /// <summary>Saves the answer to one question without checking whether it is right.</summary>
    /// <exception cref="EntityNotFoundException">No such quiz of the caller, or no such question in it.</exception>
    /// <exception cref="DomainValidationException">The answer does not fit the question.</exception>
    /// <exception cref="ConflictException">The quiz is not in progress.</exception>
    public async Task SaveAnswerAsync(Guid quizId, Guid questionId, SaveAnswerRequest request, CancellationToken cancellationToken)
    {
        var quiz = await GetOpenAsync(quizId, cancellationToken);
        quiz.SaveAnswer(questionId, request.Values ?? [], clock.UtcNow);
        await quizzes.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Makes the answers final, grades them and returns the result.</summary>
    /// <exception cref="EntityNotFoundException">No such quiz of the caller, or no such question in it.</exception>
    /// <exception cref="DomainValidationException">An answer does not fit its question, or a question is listed twice.</exception>
    /// <exception cref="ConflictException">The quiz is not in progress (for example already submitted).</exception>
    public async Task<QuizDto> SubmitAsync(Guid quizId, SubmitQuizRequest request, CancellationToken cancellationToken)
    {
        var quiz = await GetOpenAsync(quizId, cancellationToken);
        var answers = request.Answers ?? [];
        if (answers.DistinctBy(a => a.QuestionId).Count() != answers.Count)
        {
            throw new DomainValidationException("answers", "Answer every question only once.");
        }

        var now = clock.UtcNow;
        foreach (var answer in answers)
        {
            quiz.SaveAnswer(answer.QuestionId, answer.Values ?? [], now);
        }

        quiz.Submit(now);
        quiz.Grade(now);
        await quizzes.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(quiz, cancellationToken);
    }

    /// <summary>Gives a quiz up; it gets no score.</summary>
    /// <exception cref="EntityNotFoundException">No such quiz of the caller.</exception>
    /// <exception cref="ConflictException">The quiz is not in progress.</exception>
    public async Task<QuizSummaryDto> AbandonAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var quiz = await GetOpenAsync(quizId, cancellationToken);
        quiz.Abandon(clock.UtcNow);
        await quizzes.SaveChangesAsync(cancellationToken);
        return QuizSummaryDto.From(quiz);
    }

    private static IReadOnlyCollection<CardKind> ValidKinds(CreateQuizRequest request)
    {
        if (request.Count is < 1 or > Quiz.MaxQuestions)
        {
            throw new DomainValidationException("count", $"Choose between 1 and {Quiz.MaxQuestions} questions.");
        }

        var kinds = request.Kinds ?? Enum.GetValues<CardKind>();
        return kinds.Count > 0 && kinds.All(Enum.IsDefined)
            ? [.. kinds]
            : throw new DomainValidationException("kinds", "Choose at least one kind of question.");
    }

    private async Task<IEnumerable<QuizCandidate>> CandidatesAsync(Guid deckId, IReadOnlyCollection<CardKind> kinds, CancellationToken cancellationToken)
    {
        var all = await cards.ListByDeckAsync(deckId, null, cancellationToken);
        var states = (await reviewStates.ListByDeckAsync(deckId, cancellationToken)).ToDictionary(s => s.CardId);
        return all
            .Where(c => c.IsReviewable && kinds.Contains(c.Kind))
            .Select(c => new QuizCandidate(c, states.GetValueOrDefault(c.Id)));
    }

    private Task<Deck> GetOwnedDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);

    /// <summary>Loads a quiz of the caller; marks it abandoned first when its time is over.</summary>
    private async Task<Quiz> GetOwnedAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var quiz = await quizzes.FindWithQuestionsAsync(quizId, cancellationToken);
        if (quiz is null || quiz.UserId != currentUser.UserId)
        {
            throw new EntityNotFoundException(nameof(Quiz), quizId);
        }

        if (quiz.IsExpired(clock.UtcNow))
        {
            quiz.Abandon(clock.UtcNow);
            await quizzes.SaveChangesAsync(cancellationToken);
        }
        else if (quiz.EraseDeletedCards()) // a card was deleted in the moment the quiz was submitted
        {
            await quizzes.SaveChangesAsync(cancellationToken);
        }

        return quiz;
    }

    private async Task<Quiz> GetOpenAsync(Guid quizId, CancellationToken cancellationToken)
    {
        var quiz = await GetOwnedAsync(quizId, cancellationToken);
        return quiz.Status switch
        {
            QuizStatus.InProgress => quiz,
            QuizStatus.Abandoned => throw new ConflictException("This quiz was given up or not finished within 24 hours."),
            _ => throw new ConflictException("This quiz has already been submitted."),
        };
    }

    private async Task<QuizDto> ToDtoAsync(Quiz quiz, CancellationToken cancellationToken)
    {
        var deck = quiz.DeckId is { } deckId ? await GetOwnedDeckAsync(deckId, cancellationToken) : null;
        return QuizDto.From(quiz, deck?.Title);
    }
}
