namespace StudyForge.Application.Groups;

/// <summary>Study data of a group member for the leaderboard.</summary>
/// <param name="UserId">Member.</param>
/// <param name="Reviews">Reviews since the start of the week.</param>
/// <param name="StudyDays">All UTC days with at least one review.</param>
public sealed record MemberStudyRow(Guid UserId, int Reviews, IReadOnlyList<DateOnly> StudyDays);
