using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>
/// Learning statistics of the signed-in student, calculated from review logs, card states and graded quizzes.
/// <para>Days are calendar days of the student's time zone, the same as in the review queue.</para>
/// <para>History includes archived and deleted decks and deleted cards; card states and due counts cover active decks only.</para>
/// </summary>
public sealed class StatsService(
    IStatsRepository stats,
    IDeckRepository decks,
    ICardRepository cards,
    IReviewLogRepository logs,
    ReviewSettings reviewSettings,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Days shown in the heatmap: 26 weeks.</summary>
    public const int HeatmapDays = 26 * 7;

    /// <summary>A topic needs this many reviews before it is judged.</summary>
    public const int MinTopicReviews = 3;

    /// <summary>Only topics below this average grade ("Good") are weak.</summary>
    public const double WeakBelowGrade = 4;

    /// <summary>Most weak topics returned.</summary>
    public const int MaxWeakTopics = 10;

    /// <summary>Returns totals, daily activity, quiz results and per-deck figures of a period.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="DomainValidationException">The period or the time zone is invalid.</exception>
    public async Task<StatsOverviewDto> GetOverviewAsync(StatsQuery query, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var now = clock.UtcNow;
        var calendar = StudyCalendars.For(query.TimeZone);
        var (from, today) = PeriodOf(query, calendar, now);
        var (start, end) = (calendar.StartOf(from), calendar.StartOf(today.AddDays(1)));
        var shown = await DecksAsync(query.DeckId, cancellationToken);

        var activity = await stats.ListActivityAsync(userId, query.DeckId, start, end, cancellationToken);
        var attempts = await stats.ListQuizAttemptsAsync(userId, query.DeckId, start, end, cancellationToken);
        var slots = await stats.ListActiveSlotsAsync(userId, cancellationToken);
        var counts = await cards.CountByStatusAsync([.. shown.Select(d => d.Id)], cancellationToken);

        // Archived decks are out of study, so they do not count as current cards unless the student asks for one.
        var current = shown.Where(d => !d.IsArchived || d.Id == query.DeckId).Where(d => counts.ContainsKey(d.Id)).Select(d => counts[d.Id]);
        var byDay = ByDay(activity, calendar).ToDictionary(d => d.Date);

        return new StatsOverviewDto(
            from,
            today,
            slots.Count > 0 || attempts.Count > 0,
            await DueAsync(userId, query.DeckId, shown, counts, calendar, today, cancellationToken),
            StudyStreak.From(slots.Select(calendar.DateOf), today),
            CardProgressDto.From(current),
            ReviewTotalsDto.From(activity, calendar),
            [.. Enumerable.Range(0, query.Days).Select(from.AddDays).Select(d => byDay.GetValueOrDefault(d) ?? new DayActivityDto(d, 0, 0))],
            QuizTotalsDto.From(attempts),
            attempts,
            DeckRows(shown, counts, activity, attempts, calendar));
    }

    /// <summary>Returns reviews per day for the last 26 weeks (the period in the query is not used).</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="DomainValidationException">The time zone is invalid.</exception>
    public async Task<HeatmapDto> GetHeatmapAsync(StatsQuery query, CancellationToken cancellationToken)
    {
        var calendar = StudyCalendars.For(query.TimeZone);
        var (from, today) = PeriodOf(query with { Days = HeatmapDays }, calendar, clock.UtcNow);
        await DecksAsync(query.DeckId, cancellationToken);
        var rows = await stats.ListActivityAsync(
            currentUser.UserId, query.DeckId, calendar.StartOf(from), calendar.StartOf(today.AddDays(1)), cancellationToken);
        return new HeatmapDto(from, today, ByDay(rows, calendar));
    }

    /// <summary>Returns material sections and tags with the lowest average grade in the period, weakest first.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="DomainValidationException">The period or the time zone is invalid.</exception>
    public async Task<IReadOnlyList<WeakTopicDto>> GetWeakTopicsAsync(StatsQuery query, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var calendar = StudyCalendars.For(query.TimeZone);
        var (from, today) = PeriodOf(query, calendar, clock.UtcNow);
        var (start, end) = (calendar.StartOf(from), calendar.StartOf(today.AddDays(1)));
        var active = (await DecksAsync(query.DeckId, cancellationToken)).Where(d => !d.IsArchived || d.Id == query.DeckId).ToList();

        var sections = (await stats.ListSectionGradesAsync(userId, query.DeckId, start, cancellationToken))
            .Where(s => active.Exists(d => d.Id == s.DeckId))
            .Select(s => Topic(TopicKind.Section, s.Heading ?? s.FileName, s.DeckId, s.DeckTitle, s.Reviews, s.Remembered, s.GradeSum));
        var activity = await stats.ListActivityAsync(userId, query.DeckId, start, end, cancellationToken);
        var tags = active
            .SelectMany(d => d.Tags, (deck, tag) => (deck.Id, Tag: tag))
            .GroupBy(p => p.Tag, p => p.Id)
            .Select(g =>
            {
                var rows = activity.Where(r => r.DeckId is { } id && g.Contains(id)).ToList();
                return Topic(
                    TopicKind.Tag,
                    g.Key,
                    null,
                    null,
                    rows.Sum(r => r.Count),
                    rows.Where(r => r.Grade >= ReviewGrade.PassThreshold).Sum(r => r.Count),
                    rows.Sum(r => r.Grade * r.Count));
            });

        return [.. sections.Concat(tags)
            .Where(t => t.Reviews >= MinTopicReviews && t.AverageGrade < WeakBelowGrade)
            .OrderBy(t => t.AverageGrade)
            .ThenByDescending(t => t.Reviews)
            .ThenBy(t => t.Name, StringComparer.Ordinal)
            .Take(MaxWeakTopics)];
    }

    private static (DateOnly From, DateOnly Today) PeriodOf(StatsQuery query, StudyCalendar calendar, DateTimeOffset now)
    {
        if (query.Days is < 1 or > StatsQuery.MaxDays)
        {
            throw new DomainValidationException("days", $"Choose between 1 and {StatsQuery.MaxDays} days.");
        }

        var today = calendar.DateOf(now);
        return (today.AddDays(1 - query.Days), today);
    }

    private static List<DayActivityDto> ByDay(IEnumerable<ReviewActivityRow> rows, StudyCalendar calendar) =>
        [.. rows
            .GroupBy(r => calendar.DateOf(r.SlotStart))
            .OrderBy(g => g.Key)
            .Select(g => new DayActivityDto(g.Key, g.Sum(r => r.Count), g.Where(r => r.Grade >= ReviewGrade.PassThreshold).Sum(r => r.Count)))];

    private static List<DeckStatsDto> DeckRows(
        IEnumerable<Deck> shown,
        IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>> counts,
        IEnumerable<ReviewActivityRow> activity,
        IEnumerable<QuizAttemptDto> attempts,
        StudyCalendar calendar)
    {
        var reviewsOf = activity.ToLookup(r => r.DeckId);
        var quizzesOf = attempts.ToLookup(a => a.DeckId);
        return [.. shown
            .OrderBy(d => d.IsArchived)
            .ThenBy(d => d.Title, StringComparer.OrdinalIgnoreCase)
            .Select(d =>
            {
                var reviews = ReviewTotalsDto.From([.. reviewsOf[d.Id]], calendar);
                var quizzes = QuizTotalsDto.From([.. quizzesOf[d.Id]]);
                var progress = CardProgressDto.From(counts.TryGetValue(d.Id, out var c) ? [c] : []);
                return new DeckStatsDto(
                    d.Id, d.Title, d.IsArchived, progress, reviews.Total, reviews.AccuracyPercent, quizzes.Completed, quizzes.AccuracyPercent);
            })];
    }

    private static WeakTopicDto Topic(TopicKind kind, string name, Guid? deckId, string? deckTitle, int reviews, int remembered, int gradeSum) =>
        new(kind,
            name,
            deckId,
            deckTitle,
            reviews,
            Percentage.Of(remembered, reviews),
            reviews == 0 ? 0 : (double)Math.Round((decimal)gradeSum / reviews, 2, MidpointRounding.AwayFromZero));

    /// <summary>The chosen deck (checked to be the caller's), or all decks of the caller.</summary>
    private async Task<IReadOnlyList<Deck>> DecksAsync(Guid? deckId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        return deckId is { } id
            ? [await DeckService.GetOwnedAsync(decks, userId, id, cancellationToken)]
            : [.. await decks.ListByOwnerAsync(userId, archived: false, cancellationToken), .. await decks.ListByOwnerAsync(userId, archived: true, cancellationToken)];
    }

    private async Task<DueDto> DueAsync(
        Guid userId,
        Guid? deckId,
        IEnumerable<Deck> shown,
        IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>> counts,
        StudyCalendar calendar,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var due = await stats.CountDueAsync(
            userId, deckId, calendar.StartOf(today.AddDays(1)), calendar.StartOf(today.AddDays(7)), cancellationToken);
        var startedToday = await logs.CountNewCardsReviewedSinceAsync(userId, calendar.StartOf(today), cancellationToken);
        var unseen = shown.Where(d => !d.IsArchived && counts.ContainsKey(d.Id)).Sum(d => counts[d.Id].GetValueOrDefault(CardStatus.New));
        var newCards = Math.Min(unseen, Math.Max(0, reviewSettings.NewCardsPerDay - startedToday));
        return new DueDto(due.Today + newCards, due.Today, newCards, due.Week);
    }
}
