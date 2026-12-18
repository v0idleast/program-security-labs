using StudyForge.Domain.Cards;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Application.Quizzes;

/// <summary>A question as the student sees it.</summary>
/// <param name="Id">Question id.</param>
/// <param name="Order">Position from 1.</param>
/// <param name="Kind">Kind of question.</param>
/// <param name="Prompt">Text of the question; empty in a finished quiz when the card was deleted (then all texts are gone).</param>
/// <param name="Options">Options of a multiple-choice question, else empty.</param>
/// <param name="Hints">One entry (hint or <c>null</c>) per text box, empty for multiple choice.</param>
/// <param name="GivenAnswers">What the student answered so far.</param>
/// <param name="Result">Right answer, verdict and explanation; <b>always <c>null</c> until the quiz is graded</b>.</param>
public sealed record QuizQuestionDto(
    Guid Id,
    int Order,
    CardKind Kind,
    string Prompt,
    IReadOnlyList<string> Options,
    IReadOnlyList<string?> Hints,
    IReadOnlyList<string> GivenAnswers,
    QuizQuestionResultDto? Result)
{
    /// <summary>Maps a question. The result is included only when <paramref name="quiz"/> is graded.</summary>
    public static QuizQuestionDto From(Quiz quiz, QuizQuestion question) => new(
        question.Id,
        question.Order,
        question.Kind,
        question.Prompt,
        question.Options,
        question.Hints,
        question.GivenAnswers,
        quiz.Status == QuizStatus.Graded
            ? new QuizQuestionResultDto(question.IsCorrect == true, question.CorrectAnswers, question.Explanation, question.CardId)
            : null);
}
