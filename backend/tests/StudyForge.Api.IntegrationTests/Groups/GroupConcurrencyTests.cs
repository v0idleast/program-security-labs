using System.Net;
using Microsoft.Data.Sqlite;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;

namespace StudyForge.Api.IntegrationTests.Groups;

/// <summary>Requests that arrive at the same moment, against a real database file as in production.</summary>
public sealed class GroupConcurrencyTests : IDisposable
{
    private readonly string _database = Path.Combine(Path.GetTempPath(), $"studyforge-groups-{Guid.NewGuid():N}.db");
    private readonly StudyForgeApiFactory _api;

    public GroupConcurrencyTests() =>
        _api = new StudyForgeApiFactory($"Data Source={_database}", null, new Dictionary<string, string> { ["RateLimiting:JoinsPerMinute"] = "1000" });

    public void Dispose()
    {
        _api.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _database, _database + "-wal", _database + "-shm" })
        {
            File.Delete(file);
        }
    }

    private static async Task<HttpStatusCode[]> AllAtOnce(int count, Func<int, Task<HttpResponseMessage>> send) =>
        await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => send(i).StatusAsync())));

    [Fact]
    public async Task RepeatedJoin_AddsOneMembership()
    {
        var owner = await StudentClient.RegisterAsync(_api);
        var member = await StudentClient.RegisterAsync(_api);
        var group = await owner.CreateGroupAsync();

        var results = await AllAtOnce(6, _ => member.JoinAsync(group.JoinCode!));

        results.Should().ContainSingle(r => r == HttpStatusCode.OK);
        results.Should().OnlyContain(r => r == HttpStatusCode.OK || r == HttpStatusCode.Conflict);
        (await owner.GroupAsync(group.Id)).Members.Should().HaveCount(2);
    }

    [Fact]
    public async Task SeveralStudentsJoining_AllEndUpInTheGroup()
    {
        var owner = await StudentClient.RegisterAsync(_api);
        var group = await owner.CreateGroupAsync();
        var students = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => StudentClient.RegisterAsync(_api)));

        var results = await AllAtOnce(students.Length, i => students[i].JoinAsync(group.JoinCode!));

        results.Should().OnlyContain(r => r == HttpStatusCode.OK, "a change that meets another one is repeated");
        (await owner.GroupAsync(group.Id)).Members.Should().HaveCount(5);
    }

    [Fact]
    public async Task RepeatedShareAndCopy_HappenOnce()
    {
        var owner = await StudentClient.RegisterAsync(_api);
        var member = await StudentClient.RegisterAsync(_api);
        var deck = await owner.CreateDeckAsync();
        await owner.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var group = await owner.CreateGroupAsync("Double click", member);

        var shares = await AllAtOnce(5, _ => owner.ShareAsync(group.Id, deck.Id));
        var copies = await AllAtOnce(5, _ => member.CopyAsync(deck.Id));

        shares.Should().ContainSingle(r => r == HttpStatusCode.OK);
        shares.Should().OnlyContain(r => r == HttpStatusCode.OK || r == HttpStatusCode.Conflict);
        (await owner.GroupAsync(group.Id)).Decks.Should().ContainSingle();
        copies.Should().ContainSingle(r => r == HttpStatusCode.Created);
        copies.Should().OnlyContain(r => r == HttpStatusCode.Created || r == HttpStatusCode.Conflict);
        var copy = (await member.GetAsync<List<DeckDto>>("/api/decks")).Should().ContainSingle().Subject;
        copy.CardCount.Should().Be(1);
    }

    [Fact]
    public async Task RemovingAMemberWhoIsJustSharing_NeverLeavesTheirDeckBehind()
    {
        var owner = await StudentClient.RegisterAsync(_api);
        for (var round = 0; round < 8; round++)
        {
            var member = await StudentClient.RegisterAsync(_api);
            var deck = await member.CreateDeckAsync();
            var group = await owner.CreateGroupAsync("Race", member);

            var results = await AllAtOnce(2, i => i == 0
                ? member.ShareAsync(group.Id, deck.Id)
                : owner.Http.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}"));

            results[0].Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NotFound);
            results[1].Should().Be(HttpStatusCode.OK);
            (await owner.GroupAsync(group.Id)).Decks.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task DeletingAGroupSomebodyIsJoining_LeavesNothingBehind()
    {
        var owner = await StudentClient.RegisterAsync(_api);
        for (var round = 0; round < 8; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);
            var group = await owner.CreateGroupAsync("Race");

            var results = await AllAtOnce(2, i => i == 0 ? student.JoinAsync(group.JoinCode!) : owner.Http.DeleteAsync($"/api/groups/{group.Id}"));

            results[0].Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.BadRequest, HttpStatusCode.NotFound);
            results[1].Should().Be(HttpStatusCode.NoContent);
            (await student.GetAsync<List<Application.Groups.GroupSummaryDto>>("/api/groups")).Should().BeEmpty();
        }
    }
}
