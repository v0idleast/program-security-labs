namespace StudyForge.Application.Statistics;

/// <summary>Reviews per calendar day; days without reviews are left out.</summary>
/// <param name="From">First local day of the range (182 days including today).</param>
/// <param name="To">Last local day of the range (today).</param>
/// <param name="Days">Days with at least one review, in order.</param>
public sealed record HeatmapDto(DateOnly From, DateOnly To, IReadOnlyList<DayActivityDto> Days);
