namespace StudyForge.Application.Statistics;

/// <summary>A topic the student often forgets.</summary>
/// <param name="Kind">Section or tag.</param>
/// <param name="Name">Section heading, file name or tag.</param>
/// <param name="DeckId">Deck of a section; <c>null</c> for a tag.</param>
/// <param name="DeckTitle">Title of that deck.</param>
/// <param name="Reviews">Reviews in the period.</param>
/// <param name="AccuracyPercent">Share graded 3 or better.</param>
/// <param name="AverageGrade">Average grade 0–5, two decimals.</param>
public sealed record WeakTopicDto(
    TopicKind Kind, string Name, Guid? DeckId, string? DeckTitle, int Reviews, int? AccuracyPercent, double AverageGrade);
