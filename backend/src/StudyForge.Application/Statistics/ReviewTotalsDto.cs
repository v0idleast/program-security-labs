using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>Reviews of a period.</summary>
/// <param name="Total">Number of reviews.</param>
/// <param name="Remembered">Reviews graded 3 or better.</param>
/// <param name="AccuracyPercent">Remembered / total (retention); <c>null</c> without reviews.</param>
/// <param name="StudyDays">Calendar days with at least one review.</param>
/// <param name="ElapsedMs">Total answer time.</param>
/// <param name="ByGrade">Number of reviews per grade 0–5.</param>
public sealed record ReviewTotalsDto(
    int Total, int Remembered, int? AccuracyPercent, int StudyDays, long ElapsedMs, IReadOnlyDictionary<int, int> ByGrade)
{
    /// <summary>Adds up counted reviews.</summary>
    public static ReviewTotalsDto From(IReadOnlyCollection<ReviewActivityRow> rows, StudyCalendar calendar)
    {
        var total = rows.Sum(r => r.Count);
        var remembered = rows.Where(r => r.Grade >= ReviewGrade.PassThreshold).Sum(r => r.Count);
        return new ReviewTotalsDto(
            total,
            remembered,
            Percentage.Of(remembered, total),
            rows.Select(r => calendar.DateOf(r.SlotStart)).Distinct().Count(),
            rows.Sum(r => r.ElapsedMs),
            Enumerable.Range(ReviewGrade.Min, ReviewGrade.Max - ReviewGrade.Min + 1)
                .ToDictionary(g => g, g => rows.Where(r => r.Grade == g).Sum(r => r.Count)));
    }
}
