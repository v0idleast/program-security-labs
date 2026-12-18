using StudyForge.Domain.Common;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Quizzes;

/// <summary>One attempt at a practice quiz made from the cards of a deck. Quizzes never change review schedules.</summary>
/// <remarks>
/// <code>
/// Created ─Start→ InProgress ─Submit→ Submitted ─Grade→ Graded (final)
/// Created | InProgress ─Abandon→ Abandoned (final; by the student or after 24 h)
/// </code>
/// </remarks>
public sealed class Quiz : AuditableEntity
{
    /// <summary>Most questions in one quiz.</summary>
    public const int MaxQuestions = 50;

    /// <summary>How long after the start a quiz can be submitted.</summary>
    public static readonly TimeSpan TimeToFinish = TimeSpan.FromHours(24);

    private readonly List<QuizQuestion> _questions = [];

    private Quiz()
    {
    }

    /// <summary>Deck the questions come from; <c>null</c> once it is deleted. Only graded quizzes outlive their deck, without questions.</summary>
    public Guid? DeckId { get; private set; }

    /// <summary>Student who takes the quiz.</summary>
    public Guid UserId { get; private set; }

    /// <summary>Current state.</summary>
    public QuizStatus Status { get; private set; }

    /// <summary>Number of questions.</summary>
    public int QuestionCount { get; private set; }

    /// <summary>Number of correct answers; <c>null</c> until graded.</summary>
    public int? Score { get; private set; }

    /// <summary>When the student started answering.</summary>
    public DateTimeOffset? StartedAt { get; private set; }

    /// <summary>When the quiz was submitted or abandoned.</summary>
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>Concurrency token: of two simultaneous submissions only the first is saved.</summary>
    public int Version { get; private set; }

    /// <summary>The questions with the student's answers.</summary>
    public IReadOnlyList<QuizQuestion> Questions => _questions;

    /// <summary>Until when the quiz can be submitted.</summary>
    public DateTimeOffset? ExpiresAt => StartedAt + TimeToFinish;

    /// <summary>Correct answers as a whole percentage (halves round up); <c>null</c> until graded.</summary>
    public int? Percent => Score is { } score
        ? (int)Math.Round(100m * score / QuestionCount, MidpointRounding.AwayFromZero)
        : null;

    /// <summary>Puts a quiz together.</summary>
    /// <exception cref="DomainValidationException">No questions, or too many.</exception>
    public static Quiz Create(Guid deckId, Guid userId, IReadOnlyList<QuizQuestion> questions, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(questions);
        if (deckId == Guid.Empty || userId == Guid.Empty)
        {
            throw new ArgumentException("A quiz needs a deck and a student.", nameof(deckId));
        }

        if (questions.Count is < 1 or > MaxQuestions)
        {
            throw new DomainValidationException("count", $"A quiz has between 1 and {MaxQuestions} questions.");
        }

        var quiz = new Quiz { DeckId = deckId, UserId = userId, Status = QuizStatus.Created, QuestionCount = questions.Count };
        for (var i = 0; i < questions.Count; i++)
        {
            questions[i].PlaceIn(quiz.Id, i + 1);
            quiz._questions.Add(questions[i]);
        }

        quiz.MarkCreated(now);
        return quiz;
    }

    /// <summary>Whether the time to finish is over but the quiz is still open.</summary>
    public bool IsExpired(DateTimeOffset now) => Status == QuizStatus.InProgress && now >= ExpiresAt;

    /// <summary>The student begins: <c>Created → InProgress</c>.</summary>
    public void Start(DateTimeOffset now)
    {
        MoveTo(QuizStatus.InProgress, now, nameof(Start), QuizStatus.Created);
        StartedAt = now;
    }

    /// <summary>Saves the answer to one question, so an interrupted quiz can be continued. It is not checked yet.</summary>
    /// <exception cref="InvalidStateTransitionException">The quiz is not in progress or its time is over.</exception>
    /// <exception cref="EntityNotFoundException">The question is not part of this quiz.</exception>
    /// <exception cref="DomainValidationException">The answer does not fit the question.</exception>
    public void SaveAnswer(Guid questionId, IReadOnlyList<string> values, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(values);
        EnsureOpen(now, nameof(SaveAnswer));
        var question = _questions.Find(q => q.Id == questionId) ?? throw new EntityNotFoundException(nameof(QuizQuestion), questionId);
        question.Answer(values);
        Changed(now);
    }

    /// <summary>The answers become final: <c>InProgress → Submitted</c>.</summary>
    /// <exception cref="InvalidStateTransitionException">The quiz is not in progress or its time is over.</exception>
    public void Submit(DateTimeOffset now)
    {
        EnsureOpen(now, nameof(Submit));
        MoveTo(QuizStatus.Submitted, now, nameof(Submit), QuizStatus.InProgress);
        FinishedAt = now;
    }

    /// <summary>Checks every answer: <c>Submitted → Graded</c>. One point per question, no partial points.</summary>
    public void Grade(DateTimeOffset now)
    {
        MoveTo(QuizStatus.Graded, now, nameof(Grade), QuizStatus.Submitted);
        Score = _questions.Count(q => q.Grade());
        EraseDeletedCards();
    }

    /// <summary>The quiz ends without a result: <c>Created | InProgress → Abandoned</c>.</summary>
    public void Abandon(DateTimeOffset now)
    {
        MoveTo(QuizStatus.Abandoned, now, nameof(Abandon), QuizStatus.Created, QuizStatus.InProgress);
        FinishedAt = now;
        EraseDeletedCards();
    }

    /// <summary>
    /// Removes the texts of cards that no longer exist from a finished quiz. An open quiz keeps them, so that it can be finished.
    /// </summary>
    /// <param name="deleting">A card that is being deleted right now.</param>
    /// <returns>Whether anything was removed.</returns>
    public bool EraseDeletedCards(Guid? deleting = null)
    {
        if (Status is not (QuizStatus.Graded or QuizStatus.Abandoned))
        {
            return false;
        }

        var gone = _questions.FindAll(q => !q.IsErased && (q.CardId is null || q.CardId == deleting));
        gone.ForEach(q => q.Erase());
        return gone.Count > 0;
    }

    private void EnsureOpen(DateTimeOffset now, string action)
    {
        if (Status != QuizStatus.InProgress || IsExpired(now))
        {
            throw new InvalidStateTransitionException(nameof(Quiz), IsExpired(now) ? "Expired" : Status.ToString(), action);
        }
    }

    private void MoveTo(QuizStatus target, DateTimeOffset now, string action, params QuizStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
        {
            throw new InvalidStateTransitionException(nameof(Quiz), Status.ToString(), action);
        }

        Status = target;
        Changed(now);
    }

    private void Changed(DateTimeOffset now)
    {
        Version++;
        Touch(now);
    }
}
