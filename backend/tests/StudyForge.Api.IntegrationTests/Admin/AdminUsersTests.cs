using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Admin;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Groups;

namespace StudyForge.Api.IntegrationTests.Admin;

public sealed class AdminUsersTests : IDisposable
{
    private readonly StudyForgeApiFactory _api = new();

    public void Dispose() => _api.Dispose();

    private Task<StudentClient> AdminAsync() => StudentClient.AdminAsync(_api);

    private Task<StudentClient> StudentAsync(string name = "Test Student") => StudentClient.RegisterAsync(_api, name);

    [Fact]
    public async Task TheList_CanBeSearchedFilteredAndPaged()
    {
        var admin = await AdminAsync();
        var ivan = await StudentAsync("Іван Їжак");
        var ann = await StudentAsync("Ann Smith");
        await admin.BlockAsync(ann.UserId).OkAsync();

        (await admin.UsersAsync()).Should().BeEquivalentTo(new { Total = 3, Page = 1, PageSize = 20 });
        (await admin.UsersAsync("search=" + Uri.EscapeDataString(" їЖАК "))).Items.Select(u => u.Id).Should().Equal(ivan.UserId);
        (await admin.UsersAsync("search=" + Uri.EscapeDataString(ann.Email.ToUpperInvariant()))).Items.Select(u => u.Id).Should().Equal(ann.UserId);
        (await admin.UsersAsync("search=nobody")).Should().BeEquivalentTo(new { Total = 0, Items = Array.Empty<object>() });
        (await admin.UsersAsync("blocked=true")).Items.Select(u => u.Id).Should().Equal(ann.UserId);
        (await admin.UsersAsync("blocked=false&role=Student")).Items.Select(u => u.Id).Should().Equal(ivan.UserId);
        (await admin.UsersAsync("role=Admin")).Items.Should().ContainSingle().Which.IsSelf.Should().BeTrue();

        var pages = new List<AdminUserDto>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await admin.UsersAsync($"pageSize=1&page={page}");
            result.Total.Should().Be(3);
            pages.Add(result.Items.Should().ContainSingle().Subject);
        }

        pages.Select(u => u.Email).Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase);
        (await admin.UsersAsync("pageSize=1&page=4")).Items.Should().BeEmpty();
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=2147483647")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=abc")]
    [InlineData("role=Owner")]
    [InlineData("blocked=maybe")]
    public async Task WrongFilters_AreRefused(string query)
    {
        var admin = await AdminAsync();

        (await admin.Http.GetAsync($"/api/admin/users?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Blocking_EndsEverySessionAtOnce()
    {
        var admin = await AdminAsync();
        var phone = await StudentAsync();
        var laptop = await StudentClient.SignInAsync(_api, phone.Email);
        var deck = await phone.CreateDeckAsync();

        var blocked = await (await admin.BlockAsync(phone.UserId).OkAsync()).ReadAsync<AdminUserDto>();

        blocked!.IsBlocked.Should().BeTrue();
        foreach (var session in new[] { phone, laptop })
        {
            (await session.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the access token has not run out, but does not count any more");
            (await session.Http.DeleteAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await session.Http.RefreshAsync(session.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var login = await phone.Http.LoginAsync(phone.Email);
        login.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await login.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Contain("blocked");
        login.Headers.Contains("Set-Cookie").Should().BeFalse();
    }

    [Fact]
    public async Task Unblocking_NeedsANewSignIn_AndTheDataIsStillThere()
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync("Still here");
        await admin.BlockAsync(student.UserId).OkAsync();

        await admin.UnblockAsync(student.UserId).OkAsync();

        (await student.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "old tokens stay worthless");
        (await student.Http.RefreshAsync(student.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var again = await StudentClient.SignInAsync(_api, student.Email);
        (await again.GetAsync<List<DeckDto>>("/api/decks")).Should().ContainSingle(d => d.Id == deck.Id);
        (await again.Http.RefreshAsync(again.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task BlockingOneStudent_DoesNotTouchOthers()
    {
        var admin = await AdminAsync();
        var blocked = await StudentAsync("Blocked");
        var friend = await StudentAsync("Friend");
        var deck = await blocked.CreateDeckAsync("Shared");
        await blocked.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var group = await blocked.CreateGroupAsync("Group", friend);
        await blocked.ShareAsync(group.Id, deck.Id);

        await admin.BlockAsync(blocked.UserId).OkAsync();

        (await friend.GroupAsync(group.Id)).Members.Should().HaveCount(2, "members are not told about the blocking");
        (await friend.Http.RefreshAsync(friend.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DecksOfABlockedStudent_AreHiddenUntilUnblocked_CopiesStay()
    {
        var admin = await AdminAsync();
        var blocked = await StudentAsync("Blocked");
        var (friend, late) = (await StudentAsync("Friend"), await StudentAsync("Late"));
        var deck = await blocked.CreateDeckAsync("Shared");
        await blocked.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var group = await blocked.CreateGroupAsync("Group", friend, late);
        await blocked.ShareAsync(group.Id, deck.Id);
        var copy = await friend.CopyOkAsync(deck.Id);

        await admin.BlockAsync(blocked.UserId).OkAsync();

        (await late.GroupAsync(group.Id)).Decks.Should().BeEmpty();
        (await late.GetAsync<List<GroupSummaryDto>>("/api/groups"))!.Single().DeckCount.Should().Be(0);
        (await late.Http.GetAsync($"/api/groups/{group.Id}/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await late.CopyAsync(deck.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await friend.GetAsync<List<CardDto>>($"/api/decks/{copy.Id}/cards"))!.Should().ContainSingle("a copy belongs to the student who made it");

        await admin.UnblockAsync(blocked.UserId).OkAsync();
        (await late.GroupAsync(group.Id)).Decks.Should().ContainSingle();
        (await late.CopyAsync(deck.Id)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Administrators_CannotBlockThemselves()
    {
        var admin = await AdminAsync();

        foreach (var response in new[] { await admin.BlockAsync(admin.UserId), await admin.UnblockAsync(admin.UserId) })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Be(AdminService.OwnAccountMessage);
        }

        (await admin.UserAsync(admin.UserId)).IsBlocked.Should().BeFalse();
        (await AdminAsync()).UserId.Should().Be(admin.UserId, "signing in still works");
    }

    [Fact]
    public async Task RepeatedBlocking_ChangesNothingMore()
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();

        await admin.BlockAsync(student.UserId).OkAsync();
        await admin.BlockAsync(student.UserId).OkAsync();
        await admin.UnblockAsync(student.UserId).OkAsync();
        await admin.UnblockAsync(student.UserId).OkAsync();

        (await admin.AuditAsync("action=BlockUser")).Total.Should().Be(1);
        (await admin.AuditAsync("action=UnblockUser")).Total.Should().Be(1);
    }

    [Fact]
    public async Task UnblockingAnActiveAccount_DoesNotSignItOut()
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();

        await admin.UnblockAsync(student.UserId).OkAsync();

        (await student.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheAiLimit_CanBeSetAndReturnedToTheDefault()
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();
        (await admin.UserAsync(student.UserId)).Should().BeEquivalentTo(new { DailyAiQuota = (int?)null, EffectiveAiQuota = 200, AiCardsToday = 0 });

        foreach (var limit in new int?[] { 0, 1000, 7, null })
        {
            var changed = await (await admin.SetQuotaAsync(student.UserId, limit).OkAsync()).ReadAsync<AdminUserDto>();

            changed.Should().BeEquivalentTo(new { DailyAiQuota = limit, EffectiveAiQuota = limit ?? 200 });
            (await student.GetAsync<Application.Generation.AiStatusDto>("/api/ai/status"))!.Quota.Limit.Should().Be(limit ?? 200, "the student is told the same");
        }

        (await student.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.OK, "a new limit does not sign anybody out");
    }

    [Theory]
    [InlineData("{\"dailyAiQuota\":-1}")]
    [InlineData("{\"dailyAiQuota\":1001}")]
    [InlineData("{\"dailyAiQuota\":1.5}")]
    [InlineData("{\"dailyAiQuota\":\"many\"}")]
    [InlineData("{}")]
    [InlineData("")]
    public async Task WrongAiLimits_AreRefused(string body)
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();
        await admin.SetQuotaAsync(student.UserId, 42).OkAsync();

        var response = await admin.Http.PutAsync($"/api/admin/users/{student.UserId}/quota", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.UserAsync(student.UserId)).DailyAiQuota.Should().Be(42);
    }

    [Fact]
    public async Task UnknownAccounts_AreNotFound()
    {
        var admin = await AdminAsync();
        foreach (var id in new[] { Guid.NewGuid(), Guid.Empty })
        {
            (await admin.BlockAsync(id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await admin.UnblockAsync(id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await admin.SetQuotaAsync(id, 5)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task Administrators_SeeNothingOfWhatStudentsLearn()
    {
        var admin = await AdminAsync();
        var student = await StudentAsync();
        var deck = await student.CreateDeckAsync("SECRETTITLE", "SECRETSUBJECT", "secrettag");
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("SECRETQUESTION", "SECRETANSWER"));
        var group = await student.CreateGroupAsync("SECRETGROUP");
        await student.Http.DeleteAsync($"/api/decks/{deck.Id}");
        deck = await student.CreateDeckAsync("SECRETTITLE");

        foreach (var path in new[] { "users", $"users/{student.UserId}", "usage", "ai", "audit" })
        {
            var json = await admin.Http.GetStringAsync($"/api/admin/{path}");
            json.Should().NotContainEquivalentOf("secret").And.NotContainEquivalentOf("password").And.NotContainEquivalentOf("securityStamp").And.NotContainEquivalentOf("sessionStamp")
                .And.NotContainEquivalentOf("hash").And.NotContainEquivalentOf("token\"").And.NotContain(group.JoinCode!);
        }

        foreach (var path in new[] { $"/api/decks/{deck.Id}", $"/api/decks/{deck.Id}/cards", $"/api/decks/{deck.Id}/export", $"/api/cards/{card.Id}", $"/api/groups/{group.Id}" })
        {
            (await admin.Http.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.NotFound, path);
        }
    }
}
