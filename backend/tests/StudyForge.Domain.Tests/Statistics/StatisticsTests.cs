using StudyForge.Domain.Statistics;

namespace StudyForge.Domain.Tests.Statistics;

public sealed class StatisticsTests
{
    private static readonly DateOnly Today = new(2026, 3, 1);

    [Theory]
    [InlineData(0, 7, 0)]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(1, 8, 13)] // 12.5 rounds up
    [InlineData(5, 8, 63)] // 62.5 rounds up (banker's rounding would give 62)
    [InlineData(199, 200, 100)] // 99.5
    [InlineData(7, 7, 100)]
    public void Percentage_RoundsHalvesUp(int part, int whole, int expected) => Percentage.Of(part, whole).Should().Be(expected);

    [Fact]
    public void Percentage_OfNothing_IsUnknown_NotZero() => Percentage.Of(0, 0).Should().BeNull();

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(6, 5)]
    public void Percentage_RejectsImpossibleParts(int part, int whole) =>
        FluentActions.Invoking(() => Percentage.Of(part, whole)).Should().Throw<ArgumentOutOfRangeException>();

    // Days are given as "days before today".
    [Theory]
    [InlineData(new int[0], 0, 0, false)]
    [InlineData(new[] { 0 }, 1, 1, true)]
    [InlineData(new[] { 1 }, 1, 1, false)] // yesterday: today is not over yet
    [InlineData(new[] { 2 }, 0, 1, false)] // a whole day was missed
    [InlineData(new[] { 0, 1, 2 }, 3, 3, true)] // across 28 February
    [InlineData(new[] { 1, 2, 3 }, 3, 3, false)]
    [InlineData(new[] { 0, 2, 3, 4, 5 }, 1, 4, true)] // the gap restarts the current streak
    [InlineData(new[] { 2, 0, 1, 0, 1 }, 3, 3, true)] // unordered, repeated
    [InlineData(new[] { -1, 0 }, 1, 1, true)] // the future does not count
    public void Streak(int[] daysAgo, int current, int longest, bool today) =>
        StudyStreak.From(daysAgo.Select(d => Today.AddDays(-d)), Today).Should().Be(new StudyStreak(current, longest, today));

    [Fact]
    public void Calendar_UsesLocalMidnight_AlsoAcrossClockChanges()
    {
        var kyiv = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv"));

        kyiv.DateOf(Utc(2026, 1, 10, 21, 59)).Should().Be(new DateOnly(2026, 1, 10));
        kyiv.DateOf(Utc(2026, 1, 10, 22, 0)).Should().Be(new DateOnly(2026, 1, 11));
        kyiv.StartOf(new DateOnly(2026, 1, 11)).Should().Be(Utc(2026, 1, 10, 22, 0));

        // 29 March 2026 has 23 hours and 25 October has 25.
        (kyiv.StartOf(new DateOnly(2026, 3, 30)) - kyiv.StartOf(new DateOnly(2026, 3, 29))).Should().Be(TimeSpan.FromHours(23));
        (kyiv.StartOf(new DateOnly(2026, 10, 26)) - kyiv.StartOf(new DateOnly(2026, 10, 25))).Should().Be(TimeSpan.FromHours(25));
    }

    [Theory]
    [InlineData("Africa/Cairo", 2026, 4, 24)] // clocks skip midnight
    [InlineData("America/Havana", 2026, 11, 1)] // midnight happens twice
    [InlineData("Asia/Kathmandu", 2026, 6, 1)] // +05:45
    [InlineData("Pacific/Kiritimati", 2026, 6, 1)] // +14
    public void Calendar_StartOfDay_IsTheFirstInstantOfThatDay(string zone, int year, int month, int day)
    {
        var calendar = new StudyCalendar(TimeZoneInfo.FindSystemTimeZoneById(zone));
        var date = new DateOnly(year, month, day);

        var start = calendar.StartOf(date);

        calendar.DateOf(start).Should().Be(date);
        calendar.DateOf(start.AddTicks(-1)).Should().Be(date.AddDays(-1));
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) => new(year, month, day, hour, minute, 0, TimeSpan.Zero);
}
