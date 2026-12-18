using StudyForge.Domain.Groups;

namespace StudyForge.Domain.Tests.Groups;

public sealed class LeaderboardTests
{
    [Theory]
    [InlineData(7)] // Monday
    [InlineData(8)]
    [InlineData(13)] // Sunday
    public void WeekStart_IsMonday(int day) =>
        Leaderboard.WeekStart(new DateOnly(2026, 12, day)).Should().Be(new DateOnly(2026, 12, 7));

    [Fact]
    public void Rank_OrdersByReviewsThenStreak_AndSharesPlaces()
    {
        MemberActivity Member(string name, int reviews, int streak) => new(Guid.NewGuid(), name, reviews, streak);

        var rows = Leaderboard.Rank([Member("Idle", 0, 0), Member("Zoe", 10, 2), Member("Ann", 10, 2), Member("Streak", 10, 5), Member("Best", 30, 0)]);

        rows.Select(r => (r.Rank, r.Activity.Name)).Should().Equal((1, "Best"), (2, "Streak"), (3, "Ann"), (3, "Zoe"), (5, "Idle"));
    }

    [Fact]
    public void Rank_OfNobody_IsEmpty() => Leaderboard.Rank([]).Should().BeEmpty();
}
