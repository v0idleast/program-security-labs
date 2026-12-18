using Microsoft.AspNetCore.Mvc;
using StudyForge.Application.Statistics;

namespace StudyForge.Api.Controllers;

/// <summary>Learning statistics of the signed-in student.</summary>
[ApiController]
[Route("api/stats")]
[Produces("application/json")]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class StatsController(StatsService statsService) : ControllerBase
{
    /// <summary>Returns due cards, streak, reviews, card states, quiz results and per-deck figures.</summary>
    /// <param name="days">Period in days ending today (1–365, default 30).</param>
    /// <param name="deckId">Only this deck.</param>
    /// <param name="timeZone">IANA time zone for calendar days, e.g. Europe/Kyiv (default UTC).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet("overview")]
    [ProducesResponseType<StatsOverviewDto>(StatusCodes.Status200OK)]
    public Task<StatsOverviewDto> Overview(
        [FromQuery] int days = StatsQuery.DefaultDays, [FromQuery] Guid? deckId = null, [FromQuery] string? timeZone = null,
        CancellationToken cancellationToken = default) =>
        statsService.GetOverviewAsync(new StatsQuery(days, deckId, timeZone), cancellationToken);

    /// <summary>Returns the number of reviews per day for the last 26 weeks.</summary>
    [HttpGet("heatmap")]
    [ProducesResponseType<HeatmapDto>(StatusCodes.Status200OK)]
    public Task<HeatmapDto> Heatmap(
        [FromQuery] Guid? deckId = null, [FromQuery] string? timeZone = null, CancellationToken cancellationToken = default) =>
        statsService.GetHeatmapAsync(new StatsQuery(DeckId: deckId, TimeZone: timeZone), cancellationToken);

    /// <summary>Returns the material sections and tags with the lowest average grade.</summary>
    [HttpGet("weak-topics")]
    [ProducesResponseType<IReadOnlyList<WeakTopicDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<WeakTopicDto>> WeakTopics(
        [FromQuery] int days = StatsQuery.DefaultDays, [FromQuery] Guid? deckId = null, [FromQuery] string? timeZone = null,
        CancellationToken cancellationToken = default) =>
        statsService.GetWeakTopicsAsync(new StatsQuery(days, deckId, timeZone), cancellationToken);
}
