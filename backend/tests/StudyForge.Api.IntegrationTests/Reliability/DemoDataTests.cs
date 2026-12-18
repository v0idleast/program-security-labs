using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Admin;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Decks;
using StudyForge.Application.Groups;
using StudyForge.Application.Reviews;
using StudyForge.Application.Statistics;
using StudyForge.Infrastructure.Demo;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Reliability;

/// <summary>The data shown at a demonstration must be there, fit together and never mix with real data.</summary>
public sealed class DemoDataTests
{
    private const string Password = "demo-pass-42";

    private static StudyForgeApiFactory EmptyApi() => new(
        $"Data Source=studyforge-demo-{Guid.NewGuid():N};Mode=Memory;Cache=Shared",
        null,
        new Dictionary<string, string> { ["SeedAdmin:Email"] = string.Empty, ["SeedAdmin:Password"] = string.Empty });

    private static async Task SeedAsync(StudyForgeApiFactory api)
    {
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync();
    }

    [Fact]
    public async Task AllAccountsHaveSomethingToShow()
    {
        await using var api = EmptyApi();
        await SeedAsync(api);

        var student = await StudentClient.SignInAsync(api, "student@demo.test", Password);
        (await student.GetAsync<List<DeckDto>>("/api/decks"))!.Select(d => d.Title).Should().BeEquivalentTo("Cell biology", "Операційні системи");
        var stats = (await student.GetAsync<StatsOverviewDto>("/api/stats/overview"))!;
        stats.Streak.Current.Should().Be(8);
        stats.Streak.Longest.Should().Be(11);
        stats.Reviews.Total.Should().BeGreaterThan(50);
        stats.Reviews.AccuracyPercent.Should().BeInRange(70, 95);
        stats.QuizAttempts.Select(a => a.Score).Should().Equal(5, 6, 7);
        (await student.GetAsync<ReviewQueueDto>("/api/reviews/due"))!.Cards.Should().NotBeEmpty("the demonstration starts with a review");
        var group = (await student.GetAsync<List<GroupSummaryDto>>("/api/groups"))!.Should().ContainSingle().Subject;
        group.DeckCount.Should().Be(1);

        (await StudentClient.SignInAsync(api, "friend@demo.test", Password)).Should().NotBeNull();
        (await (await StudentClient.SignInAsync(api, "admin@demo.test", Password)).UsersAsync()).Total.Should().Be(3);
    }

    [Fact]
    public async Task ADatabaseWithAccounts_IsRefused()
    {
        await using var api = EmptyApi();
        await StudentClient.RegisterAsync(api);

        await FluentActions.Invoking(() => SeedAsync(api)).Should().ThrowAsync<InvalidOperationException>().WithMessage(DemoSeeder.NotEmptyMessage);

        using var scope = api.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>().Users.Should().ContainSingle();
    }
}
