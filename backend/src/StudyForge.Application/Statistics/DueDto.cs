namespace StudyForge.Application.Statistics;

/// <summary>What there is to study now, by the rules of the review queue (UTC days, active decks).</summary>
/// <param name="Today">Cards to study today: <paramref name="Reviews"/> + <paramref name="NewCards"/>.</param>
/// <param name="Reviews">Started cards due today or overdue.</param>
/// <param name="NewCards">New cards still allowed today.</param>
/// <param name="ThisWeek">Started cards due within seven days including today, or overdue.</param>
public sealed record DueDto(int Today, int Reviews, int NewCards, int ThisWeek);
