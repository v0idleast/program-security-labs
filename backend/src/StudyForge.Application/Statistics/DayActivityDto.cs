namespace StudyForge.Application.Statistics;

/// <summary>Reviews of one calendar day.</summary>
/// <param name="Date">Local calendar day of the student.</param>
/// <param name="Reviews">Reviews on that day.</param>
/// <param name="Remembered">Reviews graded 3 or better.</param>
public sealed record DayActivityDto(DateOnly Date, int Reviews, int Remembered);
