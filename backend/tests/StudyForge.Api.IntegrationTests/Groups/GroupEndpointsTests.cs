using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Groups;
using StudyForge.Domain.Groups;

namespace StudyForge.Api.IntegrationTests.Groups;

/// <summary>Creating groups, joining, roles and losing access.</summary>
public sealed class GroupEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    /// <summary>Every endpoint of a group; the last value says whether only the owner may use it.</summary>
    private static IEnumerable<(string Name, Func<HttpClient, Task<HttpResponseMessage>> Send, bool OwnerOnly)> Endpoints(
        Guid groupId, Guid memberId, Guid deckId)
    {
        var url = $"/api/groups/{groupId}";
        yield return ("get", c => c.GetAsync(url), false);
        yield return ("leaderboard", c => c.GetAsync($"{url}/leaderboard"), false);
        yield return ("view deck", c => c.GetAsync($"{url}/decks/{deckId}"), false);
        yield return ("share", c => Post(c, $"{url}/decks", new ShareDeckRequest(deckId)), false);
        yield return ("leave", c => Post(c, $"{url}/leave"), false);
        yield return ("unshare", c => c.DeleteAsync($"{url}/decks/{deckId}"), true);
        yield return ("rename", c => Put(c, url, new SaveGroupRequest("Hacked")), true);
        yield return ("replace code", c => Post(c, $"{url}/join-code"), true);
        yield return ("remove member", c => c.DeleteAsync($"{url}/members/{memberId}"), true);
        yield return ("delete", c => c.DeleteAsync(url), true);

        static Task<HttpResponseMessage> Post(HttpClient c, string to, object? body = null) =>
            System.Net.Http.Json.HttpClientJsonExtensions.PostAsJsonAsync(c, to, body ?? new { }, ApiJson.Options);
        static Task<HttpResponseMessage> Put(HttpClient c, string to, object body) =>
            System.Net.Http.Json.HttpClientJsonExtensions.PutAsJsonAsync(c, to, body, ApiJson.Options);
    }

    private Task<StudentClient> StudentAsync(string name = "Test Student") => StudentClient.RegisterAsync(factory, name);

    [Fact]
    public async Task CreateJoinAndRead_ShowsEachSideWhatItMaySee()
    {
        var olena = await StudentAsync("Olena");
        var taras = await StudentAsync("Taras");
        var group = await olena.CreateGroupAsync("  Cell biology ");
        group.Should().BeEquivalentTo(new { Name = "Cell biology", Role = GroupRole.Owner });
        group.JoinCode.Should().HaveLength(8);

        (await taras.GetAsync<List<GroupSummaryDto>>("/api/groups")).Should().BeEmpty();
        var joined = (await (await taras.JoinAsync(group.JoinCode!.ToLowerInvariant().Insert(4, "-"))).ReadAsync<GroupDto>())!;

        joined.Role.Should().Be(GroupRole.Member);
        joined.JoinCode.Should().BeNull("only the owner invites");
        joined.Members.Select(m => (m.UserId, m.DisplayName, m.Role)).Should().Equal(
            (olena.UserId, "Olena", GroupRole.Owner), (taras.UserId, "Taras", GroupRole.Member));
        (await taras.GetAsync<List<GroupSummaryDto>>("/api/groups")).Should().ContainSingle()
            .Which.Should().Be(new GroupSummaryDto(group.Id, "Cell biology", GroupRole.Member, 2, 0));
        (await olena.GetAsync<List<GroupSummaryDto>>("/api/groups")).Should().ContainSingle().Which.Role.Should().Be(GroupRole.Owner);

        foreach (var path in new[] { $"/api/groups/{group.Id}", $"/api/groups/{group.Id}/leaderboard", "/api/groups" })
        {
            var json = await taras.Http.GetStringAsync(path);
            json.Should().NotContain("@", "email addresses stay private").And.NotContain(group.JoinCode);
        }
    }

    [Fact]
    public async Task InvalidInput_IsRefused()
    {
        var student = await StudentAsync();

        foreach (var name in new[] { "", "   ", new string('x', 61) })
        {
            (await student.PostAsync("/api/groups", new { name }).StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
        }

        foreach (var code in new[] { "", "ABC", "ABCD2345", "' OR 1=1 --" })
        {
            var response = await student.JoinAsync(code);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Keys.Should().ContainSingle(k => k.Equals("code", StringComparison.OrdinalIgnoreCase));
        }

        (await student.GetAsync<List<GroupSummaryDto>>("/api/groups")).Should().BeEmpty();
    }

    [Fact]
    public async Task JoiningTwice_IsAConflict_AndChangesNothing()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var group = await owner.CreateGroupAsync("Twice", member);

        (await member.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.Conflict);
        (await owner.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.Conflict);

        var after = await owner.GroupAsync(group.Id);
        after.Members.Should().HaveCount(2);
        after.Role.Should().Be(GroupRole.Owner, "joining must not turn an owner into a member");
    }

    [Fact]
    public async Task Outsiders_Get404Everywhere_EvenWithAnAdminAccount()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var deck = await owner.CreateDeckAsync();
        await owner.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var group = await owner.CreateGroupAsync("Closed", member);
        await owner.ShareAsync(group.Id, deck.Id);
        var outsider = await StudentAsync();
        var admin = factory.CreateClient();
        var login = await (await admin.LoginAsync(StudyForgeApiFactory.AdminEmail, StudyForgeApiFactory.AdminPassword)).ReadAuthAsync();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        foreach (var (name, send, _) in Endpoints(group.Id, member.UserId, deck.Id))
        {
            (await send(outsider.Http)).StatusCode.Should().Be(HttpStatusCode.NotFound, name);
            (await send(admin)).StatusCode.Should().Be(HttpStatusCode.NotFound, $"{name} as admin");
            (await send(factory.CreateClient())).StatusCode.Should().Be(HttpStatusCode.Unauthorized, $"{name} without signing in");
        }

        (await outsider.CopyAsync(deck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await owner.GroupAsync(group.Id)).Should().BeEquivalentTo(new { Name = "Closed", group.JoinCode });
    }

    [Fact]
    public async Task Members_CannotUseOwnerActions()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var other = await StudentAsync();
        var deck = await owner.CreateDeckAsync();
        var group = await owner.CreateGroupAsync("Roles", member, other);
        await owner.ShareAsync(group.Id, deck.Id);

        foreach (var victim in new[] { other, owner, member })
        {
            foreach (var (name, send, _) in Endpoints(group.Id, victim.UserId, deck.Id).Where(e => e.OwnerOnly))
            {
                (await send(member.Http)).StatusCode.Should().Be(HttpStatusCode.Forbidden, name);
            }
        }

        var after = await owner.GroupAsync(group.Id);
        after.Should().BeEquivalentTo(new { Name = "Roles", group.JoinCode, Role = GroupRole.Owner });
        after.Members.Should().HaveCount(3);
        after.Decks.Should().ContainSingle();
    }

    [Fact]
    public async Task OwnerOfAnotherGroup_HasNoPowerHere()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var stranger = await StudentAsync();
        var group = await owner.CreateGroupAsync("First", member);
        var foreign = await stranger.CreateGroupAsync("Second");

        // Their own group id with a member of the other group, and the other way round.
        (await stranger.Http.DeleteAsync($"/api/groups/{foreign.Id}/members/{member.UserId}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await stranger.Http.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await owner.GroupAsync(group.Id)).Members.Should().HaveCount(2);
    }

    [Fact]
    public async Task Owner_RenamesAndReplacesTheCode_AndTheOldCodeStopsWorking()
    {
        var owner = await StudentAsync();
        var late = await StudentAsync();
        var group = await owner.CreateGroupAsync("Old name");

        (await owner.PutAsync($"/api/groups/{group.Id}", new SaveGroupRequest("New name")).StatusAsync()).Should().Be(HttpStatusCode.OK);
        var replaced = (await (await owner.PostAsync($"/api/groups/{group.Id}/join-code")).ReadAsync<GroupDto>())!;

        replaced.Name.Should().Be("New name");
        replaced.JoinCode.Should().NotBe(group.JoinCode);
        (await late.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
        (await late.JoinAsync(replaced.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Leaving_EndsAccessAndOwnShares_ButAllowsComingBack()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var deck = await member.CreateDeckAsync("From the member");
        var group = await owner.CreateGroupAsync("Leave", member);
        await member.ShareAsync(group.Id, deck.Id);
        (await owner.GroupAsync(group.Id)).Decks.Should().ContainSingle();

        (await member.PostAsync($"/api/groups/{group.Id}/leave").StatusAsync()).Should().Be(HttpStatusCode.NoContent);

        (await member.Http.GetAsync($"/api/groups/{group.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await member.PostAsync($"/api/groups/{group.Id}/leave").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        var after = await owner.GroupAsync(group.Id);
        after.Members.Should().ContainSingle();
        after.Decks.Should().BeEmpty();
        (await owner.Http.GetAsync($"/api/groups/{group.Id}/decks/{deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await owner.CopyAsync(deck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);

        (await member.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.OK);
        (await owner.GroupAsync(group.Id)).Decks.Should().BeEmpty("shares do not come back by themselves");
    }

    [Fact]
    public async Task RemovedMember_LosesAccessAtOnce_AndCannotUseTheOldCode()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var group = await owner.CreateGroupAsync("Remove", member);
        var ownersDeck = await owner.CreateDeckAsync();
        await owner.CreateCardAsync(ownersDeck.Id, new BasicCardContent("Q", "A"));
        await owner.ShareAsync(group.Id, ownersDeck.Id);
        var membersDeck = await member.CreateDeckAsync();
        await member.ShareAsync(group.Id, membersDeck.Id);

        var after = (await (await owner.Http.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}")).ReadAsync<GroupDto>())!;

        after.Members.Should().ContainSingle();
        after.Decks.Should().ContainSingle().Which.DeckId.Should().Be(ownersDeck.Id);
        foreach (var (name, send, _) in Endpoints(group.Id, owner.UserId, ownersDeck.Id))
        {
            (await send(member.Http)).StatusCode.Should().Be(HttpStatusCode.NotFound, name);
        }

        (await member.CopyAsync(ownersDeck.Id).StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        (await member.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.BadRequest, "removal replaces the code");
        (await owner.Http.DeleteAsync($"/api/groups/{group.Id}/members/{member.UserId}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Owner_CannotLeaveOrBeRemoved()
    {
        var owner = await StudentAsync();
        var group = await owner.CreateGroupAsync();

        (await owner.PostAsync($"/api/groups/{group.Id}/leave").StatusAsync()).Should().Be(HttpStatusCode.Conflict);
        (await owner.Http.DeleteAsync($"/api/groups/{group.Id}/members/{owner.UserId}").StatusAsync()).Should().Be(HttpStatusCode.Conflict);
        (await owner.GroupAsync(group.Id)).Members.Should().ContainSingle();
    }

    [Fact]
    public async Task DeletedGroup_IsGoneForEverybody_AndDeletingTwiceIs404()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var deck = await owner.CreateDeckAsync();
        var group = await owner.CreateGroupAsync("Delete", member);
        await owner.ShareAsync(group.Id, deck.Id);

        (await owner.Http.DeleteAsync($"/api/groups/{group.Id}").StatusAsync()).Should().Be(HttpStatusCode.NoContent);

        (await owner.Http.DeleteAsync($"/api/groups/{group.Id}").StatusAsync()).Should().Be(HttpStatusCode.NotFound);
        foreach (var (name, send, _) in Endpoints(group.Id, member.UserId, deck.Id))
        {
            (await send(member.Http)).StatusCode.Should().Be(HttpStatusCode.NotFound, name);
        }

        (await member.JoinAsync(group.JoinCode!).StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
        (await owner.Http.GetAsync($"/api/decks/{deck.Id}").StatusAsync()).Should().Be(HttpStatusCode.OK, "decks outlive the group");
    }

    [Fact]
    public async Task GuessingCodes_IsRateLimitedPerStudent()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:JoinsPerMinute", "2"));
        var guesser = await StudentClient.RegisterAsync(limited);
        var honest = await StudentClient.RegisterAsync(limited);

        (await guesser.JoinAsync("ABCD2345").StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
        (await guesser.JoinAsync("ABCD2346").StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
        (await guesser.JoinAsync("ABCD2347").StatusAsync()).Should().Be(HttpStatusCode.TooManyRequests);
        (await honest.JoinAsync("ABCD2345").StatusAsync()).Should().Be(HttpStatusCode.BadRequest);
    }
}
