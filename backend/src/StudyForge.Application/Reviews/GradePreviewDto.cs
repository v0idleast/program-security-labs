namespace StudyForge.Application.Reviews;

/// <summary>The interval a grade would give, shown on the grade buttons ("Good · 6d").</summary>
/// <param name="Grade">SM-2 grade 0–5.</param>
/// <param name="IntervalDays">Days until the next review if this grade is chosen.</param>
public sealed record GradePreviewDto(int Grade, int IntervalDays);
