namespace StudyForge.Application.Statistics;

/// <summary>Started cards waiting for review.</summary>
/// <param name="Today">Due today or overdue.</param>
/// <param name="Week">Due within seven days including today, or overdue.</param>
public sealed record DueCounts(int Today, int Week);
