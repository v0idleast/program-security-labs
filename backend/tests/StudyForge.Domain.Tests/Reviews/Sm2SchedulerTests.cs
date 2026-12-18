using StudyForge.Domain.Reviews;

namespace StudyForge.Domain.Tests.Reviews;

public sealed class Sm2SchedulerTests
{
    private readonly Sm2Scheduler _scheduler = new();

    /// <summary>Runs a series of grades from a new card and returns the state after each review.</summary>
    private List<SchedulingState> Run(params int[] grades)
    {
        var state = SchedulingState.Initial;
        var result = new List<SchedulingState>();
        foreach (var grade in grades)
        {
            state = _scheduler.Schedule(state, ReviewGrade.From(grade));
            result.Add(state);
        }

        return result;
    }

    [Fact]
    public void Good_EveryTime_KeepsEase_AndGivesIntervals_1_6_15_38_95()
    {
        var states = Run(4, 4, 4, 4, 4);

        states.Select(s => s.IntervalDays).Should().Equal(1, 6, 15, 38, 95); // 15·2.5 = 37.5 → 38 (halves round up)
        states.Select(s => s.Repetitions).Should().Equal(1, 2, 3, 4, 5);
        states.Should().AllSatisfy(s => s.EaseFactor.Should().Be(2.5));
    }

    [Fact]
    public void Easy_EveryTime_RaisesEaseBy0_1_AndGrowsWithThePreviousEase()
    {
        var states = Run(5, 5, 5, 5);

        states.Select(s => s.EaseFactor).Should().Equal(2.6, 2.7, 2.8, 2.9);
        // I3 = round(6 · 2.7) = 16 (EF before the 3rd review), I4 = round(16 · 2.8) = 44.8 → 45
        states.Select(s => s.IntervalDays).Should().Equal(1, 6, 16, 45);
    }

    [Fact]
    public void Hard_EveryTime_LowersEaseBy0_14()
    {
        var states = Run(3, 3, 3, 3);

        states.Select(s => s.EaseFactor).Should().Equal(2.36, 2.22, 2.08, 1.94);
        // I3 = round(6 · 2.22) = 13.32 → 13, I4 = round(13 · 2.08) = 27.04 → 27
        states.Select(s => s.IntervalDays).Should().Equal(1, 6, 13, 27);
    }

    [Theory]
    [InlineData(5, 2.6)]
    [InlineData(4, 2.5)]
    [InlineData(3, 2.36)]
    [InlineData(2, 2.18)]
    [InlineData(1, 1.96)]
    [InlineData(0, 1.7)]
    public void EaseFactor_FollowsTheSm2Formula(int grade, double expected)
    {
        Sm2Scheduler.NextEaseFactor(2.5, ReviewGrade.From(grade)).Should().Be(expected);
    }

    [Fact]
    public void EaseFactor_NeverDropsBelow1_3()
    {
        var states = Run(0, 0, 0, 0);

        states.Select(s => s.EaseFactor).Should().Equal(1.7, 1.3, 1.3, 1.3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Lapse_ResetsRepetitions_AndRestartsWithOneDay(int grade)
    {
        var mature = new SchedulingState(2.5, 95, 5);

        var next = _scheduler.Schedule(mature, ReviewGrade.From(grade));

        next.Repetitions.Should().Be(0);
        next.IntervalDays.Should().Be(1);
        next.EaseFactor.Should().Be(Sm2Scheduler.NextEaseFactor(2.5, ReviewGrade.From(grade)));
    }

    [Fact]
    public void AfterLapse_TheCardIsRelearnt_1_6_ThenGrowsWithTheLowerEase()
    {
        var states = Run(4, 4, 4, 1, 4, 4, 4);

        states.Select(s => s.IntervalDays).Should().Equal(1, 6, 15, 1, 1, 6, 12); // 6 · 1.96 = 11.76 → 12
        states[3].EaseFactor.Should().Be(1.96);
    }

    [Fact]
    public void Interval_IsCappedAt100Years()
    {
        var next = _scheduler.Schedule(new SchedulingState(2.5, 30_000, 10), ReviewGrade.Easy);

        next.IntervalDays.Should().Be(SchedulingState.MaxIntervalDays);
    }

    [Fact]
    public void Kind_IsSm2()
    {
        _scheduler.Kind.Should().Be(ReviewSchedulerKind.Sm2);
    }
}
