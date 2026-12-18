using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Domain.Tests.Reviews;

public sealed class ReviewStateTests
{
    private static readonly DateTimeOffset Evening = new(2026, 12, 1, 20, 30, 0, TimeSpan.Zero);
    private readonly Guid _cardId = Guid.NewGuid();

    [Fact]
    public void StartFor_GivesInitialSm2Values_DueNow()
    {
        var state = ReviewState.StartFor(_cardId, Evening);

        state.CardId.Should().Be(_cardId);
        state.Scheduling.Should().Be(SchedulingState.Initial);
        state.DueAt.Should().Be(Evening);
        state.IsDue(Evening, StudyCalendar.Utc).Should().BeTrue();
        state.LastReviewedAt.Should().BeNull();
        state.ReviewCount.Should().Be(0);
    }

    [Fact]
    public void StartFor_RequiresACard()
    {
        FluentActions.Invoking(() => ReviewState.StartFor(Guid.Empty, Evening)).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Apply_StoresSchedulerResult_AndDueDateIsNowPlusInterval()
    {
        var state = ReviewState.StartFor(_cardId, Evening);

        var first = state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Evening, StudyCalendar.Utc);
        var second = state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Evening.AddDays(1), StudyCalendar.Utc);

        first.Should().Be(new ReviewOutcome(0, 1, false));
        second.Should().Be(new ReviewOutcome(1, 6, false));
        state.IntervalDays.Should().Be(6);
        state.Repetitions.Should().Be(2);
        state.ReviewCount.Should().Be(2);
        state.Version.Should().Be(2);
        state.LastReviewedAt.Should().Be(Evening.AddDays(1));
        state.DueAt.Should().Be(Evening.AddDays(7));
    }

    [Fact]
    public void Apply_CountsLapses()
    {
        var state = ReviewState.StartFor(_cardId, Evening);

        var outcome = state.Apply(new Sm2Scheduler(), ReviewGrade.Again, Evening, StudyCalendar.Utc);

        outcome.Lapsed.Should().BeTrue();
        state.Lapses.Should().Be(1);
        state.Repetitions.Should().Be(0);
    }

    [Fact]
    public void Apply_ConvertsLocalTimesToUtc()
    {
        var kyiv = new DateTimeOffset(2026, 12, 1, 22, 30, 0, TimeSpan.FromHours(2));
        var state = ReviewState.StartFor(_cardId, kyiv);

        state.Apply(new Sm2Scheduler(), ReviewGrade.Good, kyiv, StudyCalendar.Utc);

        state.DueAt.Offset.Should().Be(TimeSpan.Zero);
        state.DueAt.Should().Be(new DateTimeOffset(2026, 12, 2, 20, 30, 0, TimeSpan.Zero));
    }

    [Fact]
    public void IsDue_WholeDueDay_FromUtcMidnight_ButNotTheDayBefore()
    {
        var state = ReviewState.StartFor(_cardId, Evening);
        state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Evening, StudyCalendar.Utc); // due 2026-12-02 20:30 UTC

        state.IsDue(Evening, StudyCalendar.Utc).Should().BeFalse("a reviewed card is never due again on the same day");
        state.IsDue(new DateTimeOffset(2026, 12, 1, 23, 59, 59, TimeSpan.Zero), StudyCalendar.Utc).Should().BeFalse();
        state.IsDue(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), StudyCalendar.Utc).Should().BeTrue("the due day has started");
        state.IsDue(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero), StudyCalendar.Utc).Should().BeTrue("overdue cards stay due");
    }

    [Fact]
    public void IsDue_FollowsTheStudentsMidnight_NotUtc()
    {
        var kyiv = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"));
        var state = ReviewState.StartFor(_cardId, Evening);
        state.Apply(new Sm2Scheduler(), ReviewGrade.Good, new DateTimeOffset(2026, 12, 1, 23, 30, 0, TimeSpan.FromHours(2)), kyiv);

        state.IsDue(new DateTimeOffset(2026, 12, 1, 23, 59, 0, TimeSpan.FromHours(2)), kyiv).Should().BeFalse();
        state.IsDue(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.FromHours(2)), kyiv).Should().BeTrue("the next day has started in Kyiv");
        state.IsDue(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.FromHours(2)), StudyCalendar.Utc).Should().BeFalse("it is still 22:00 in UTC");
    }

    [Theory]
    [InlineData("2026-10-25T00:10:00+03:00", "2026-10-26T00:10:00+02:00")] // 25-hour day: 24 hours later it is still 25 October
    [InlineData("2026-03-28T23:45:00+02:00", "2026-03-29T23:45:00+03:00")] // 23-hour day
    [InlineData("2026-03-28T03:30:00+02:00", "2026-03-29T04:00:00+03:00")] // 03:30 does not exist on 29 March
    public void Apply_OverAClockChange_MovesExactlyOneCalendarDay(string reviewedAt, string dueAt)
    {
        var kyiv = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"));
        var now = DateTimeOffset.Parse(reviewedAt, System.Globalization.CultureInfo.InvariantCulture);
        var state = ReviewState.StartFor(_cardId, now);

        state.Apply(new Sm2Scheduler(), ReviewGrade.Good, now, kyiv);

        state.DueAt.Should().Be(DateTimeOffset.Parse(dueAt, System.Globalization.CultureInfo.InvariantCulture));
        kyiv.DateOf(state.DueAt).Should().Be(kyiv.DateOf(now).AddDays(1));
        state.IsDue(now.AddMinutes(1), kyiv).Should().BeFalse("the same review must not count twice");
    }

    [Fact]
    public void Apply_WithLeitner_UsesTheSameStateFields()
    {
        var state = ReviewState.StartFor(_cardId, Evening);

        state.Apply(new LeitnerScheduler(), ReviewGrade.Good, Evening, StudyCalendar.Utc);

        state.IntervalDays.Should().Be(3);
        state.EaseFactor.Should().Be(SchedulingState.InitialEaseFactor);
        state.DueAt.Should().Be(Evening.AddDays(3));
    }
}
