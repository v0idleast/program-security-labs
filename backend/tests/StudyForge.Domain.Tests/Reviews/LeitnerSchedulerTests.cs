using StudyForge.Domain.Reviews;

namespace StudyForge.Domain.Tests.Reviews;

public sealed class LeitnerSchedulerTests
{
    private readonly LeitnerScheduler _scheduler = new();

    [Fact]
    public void Remembered_MovesUpOneBoxEachTime_UpToBox5()
    {
        var state = SchedulingState.Initial;
        var intervals = new List<int>();
        for (var i = 0; i < 6; i++)
        {
            state = _scheduler.Schedule(state, ReviewGrade.Good);
            intervals.Add(state.IntervalDays);
        }

        // New card is in box 1; the first success moves it to box 2 (3 days) … box 5 (30 days) stays.
        intervals.Should().Equal(3, 7, 14, 30, 30, 30);
    }

    [Fact]
    public void Forgotten_GoesBackToBox1()
    {
        var inBox5 = new SchedulingState(2.5, 30, 6);

        var next = _scheduler.Schedule(inBox5, ReviewGrade.Again);

        next.IntervalDays.Should().Be(1);
        next.Repetitions.Should().Be(0);
        LeitnerScheduler.BoxFor(next.Repetitions).Should().Be(1);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(4, 5)]
    [InlineData(50, 5)]
    public void BoxFor_IsRepetitionsPlusOne_Capped(int repetitions, int box)
    {
        LeitnerScheduler.BoxFor(repetitions).Should().Be(box);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnyPassingGrade_CountsTheSame_AndEaseIsUntouched(int grade)
    {
        var next = _scheduler.Schedule(new SchedulingState(1.8, 3, 1), ReviewGrade.From(grade));

        next.Should().Be(new SchedulingState(1.8, 7, 2));
    }

    [Fact]
    public void BothSchedulers_AreInterchangeableThroughTheInterface()
    {
        IReviewScheduler[] schedulers = [new Sm2Scheduler(), new LeitnerScheduler()];

        schedulers.Select(s => s.Schedule(SchedulingState.Initial, ReviewGrade.Good).IntervalDays).Should().Equal(1, 3);
        schedulers.Select(s => s.Kind).Should().Equal(ReviewSchedulerKind.Sm2, ReviewSchedulerKind.Leitner);
    }
}
