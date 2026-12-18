using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Quizzes;

namespace StudyForge.Api.Controllers;

/// <summary>
/// Practice quizzes of the signed-in student, made from the accepted cards of one deck. Right answers are returned only
/// after submission. Quizzes do not affect the review schedule.
/// </summary>
[ApiController]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class QuizzesController(QuizService quizService) : ControllerBase
{
    /// <summary>Starts a quiz. With fewer suitable cards than `count` the quiz is shorter.</summary>
    /// <response code="201">Started; the body holds the questions.</response>
    /// <response code="400">`count` outside 1–50, or no kinds.</response>
    /// <response code="404">No such deck of the caller.</response>
    /// <response code="409">The deck is archived, has no suitable cards, or already has an unfinished quiz.</response>
    [HttpPost("api/decks/{deckId:guid}/quizzes")]
    [ProducesResponseType<QuizDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<QuizDto>> Create(Guid deckId, CreateQuizRequest request, CancellationToken cancellationToken)
    {
        var quiz = await quizService.CreateAsync(deckId, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = quiz.Summary.Id }, quiz);
    }

    /// <summary>Returns the quiz history of a deck, newest first (at most 50).</summary>
    /// <response code="404">No such deck of the caller.</response>
    [HttpGet("api/decks/{deckId:guid}/quizzes")]
    [ProducesResponseType<IReadOnlyList<QuizSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<QuizSummaryDto>> List(Guid deckId, CancellationToken cancellationToken) =>
        quizService.ListAsync(deckId, cancellationToken);

    /// <summary>Returns a quiz; `result` of every question is null until the quiz is graded.</summary>
    /// <response code="404">No such quiz of the caller.</response>
    [HttpGet("api/quizzes/{id:guid}")]
    [ProducesResponseType<QuizDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<QuizDto> Get(Guid id, CancellationToken cancellationToken) => quizService.GetAsync(id, cancellationToken);

    /// <summary>Saves the answer to one question, so the quiz can be continued later. Does not tell whether it is right.</summary>
    /// <response code="204">Saved.</response>
    /// <response code="400">The answer does not fit the question.</response>
    /// <response code="404">No such quiz of the caller, or no such question in it.</response>
    /// <response code="409">The quiz is no longer in progress.</response>
    [HttpPut("api/quizzes/{id:guid}/answers/{questionId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveAnswer(Guid id, Guid questionId, SaveAnswerRequest request, CancellationToken cancellationToken)
    {
        await quizService.SaveAnswerAsync(id, questionId, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Submits and grades a quiz. Unanswered questions count as wrong.</summary>
    /// <response code="200">Graded; the body holds score, right answers and explanations.</response>
    /// <response code="400">An answer does not fit its question.</response>
    /// <response code="404">No such quiz of the caller, or no such question in it.</response>
    /// <response code="409">Already submitted, given up, or older than 24 hours.</response>
    [HttpPost("api/quizzes/{id:guid}/submit")]
    [ProducesResponseType<QuizDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<QuizDto> Submit(Guid id, SubmitQuizRequest request, CancellationToken cancellationToken) =>
        quizService.SubmitAsync(id, request, cancellationToken);

    /// <summary>Gives a quiz up; it gets no score.</summary>
    /// <response code="404">No such quiz of the caller.</response>
    /// <response code="409">The quiz is no longer in progress.</response>
    [HttpPost("api/quizzes/{id:guid}/abandon")]
    [ProducesResponseType<QuizSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<QuizSummaryDto> Abandon(Guid id, CancellationToken cancellationToken) => quizService.AbandonAsync(id, cancellationToken);
}
