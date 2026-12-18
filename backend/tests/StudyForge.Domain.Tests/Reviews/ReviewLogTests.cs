using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Domain.Tests.Reviews;

public sealed class ReviewLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly Guid _deckId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public void Record_CopiesTheReview_AndMarksTheFirstReviewAsNew()
    {
        var state = ReviewState.StartFor(Guid.NewGuid(), Now);
        var outcome = state.Apply(new Sm2Scheduler(), ReviewGrade.Easy, Now, StudyCalendar.Utc);

        var log = ReviewLog.Record(state, _deckId, _userId, ReviewGrade.Easy, outcome, ReviewSchedulerKind.Sm2, 4200, Now);

        log.CardId.Should().Be(state.CardId);
        log.DeckId.Should().Be(_deckId);
        log.UserId.Should().Be(_userId);
        log.Grade.Should().Be(5);
        log.ReviewedAt.Should().Be(Now);
        log.ElapsedMs.Should().Be(4200);
        log.PreviousIntervalDays.Should().Be(0);
        log.NewIntervalDays.Should().Be(1);
        log.EaseFactor.Should().Be(2.6);
        log.WasNew.Should().BeTrue();
        log.Scheduler.Should().Be(ReviewSchedulerKind.Sm2);

        var again = state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Now.AddDays(1), StudyCalendar.Utc);
        ReviewLog.Record(state, _deckId, _userId, ReviewGrade.Good, again, ReviewSchedulerKind.Sm2, 0, Now.AddDays(1))
            .WasNew.Should().BeFalse();
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(ReviewLog.MaxElapsedMs + 1, ReviewLog.MaxElapsedMs)]
    public void Record_ClampsElapsedTime(int elapsed, int stored)
    {
        var state = ReviewState.StartFor(Guid.NewGuid(), Now);
        var outcome = state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Now, StudyCalendar.Utc);

        ReviewLog.Record(state, _deckId, _userId, ReviewGrade.Good, outcome, ReviewSchedulerKind.Sm2, elapsed, Now)
            .ElapsedMs.Should().Be(stored);
    }

    [Fact]
    public void Record_RequiresAUser()
    {
        var state = ReviewState.StartFor(Guid.NewGuid(), Now);
        var outcome = state.Apply(new Sm2Scheduler(), ReviewGrade.Good, Now, StudyCalendar.Utc);

        FluentActions.Invoking(() => ReviewLog.Record(state, _deckId, Guid.Empty, ReviewGrade.Good, outcome, ReviewSchedulerKind.Sm2, 0, Now))
            .Should().Throw<ArgumentException>();
    }
}
