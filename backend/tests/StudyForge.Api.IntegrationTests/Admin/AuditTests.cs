using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Domain.Auditing;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Admin;

public sealed class AuditTests : IDisposable
{
    private readonly StudyForgeApiFactory _factory = new();
    private readonly MutableClock _clock = new();
    private readonly WebApplicationFactory<Program> _api;

    public AuditTests() => _api = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IClock>(_clock)));

    public void Dispose()
    {
        _api.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task SignificantActions_AreRecordedWithActorTargetTimeAndOutcome()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api, "Олена");
        var deck = await student.CreateDeckAsync("PRIVATE-DECK");
        var document = await student.UploadOkAsync(deck.Id, "PRIVATE-FILE.txt", "Osmosis is the diffusion of water through a membrane."u8.ToArray());
        await student.WaitUntilProcessedAsync(document.Id);
        var job = await (await student.PostAsync($"/api/documents/{document.Id}/generate", new { count = 2, kinds = new[] { "Basic" }, generator = "RuleBased" })).ReadAsync<JsonElement>();
        await WaitUntilIdleAsync(student, document.Id);
        (await student.Http.DeleteAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await student.Http.DeleteAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var group = await student.CreateGroupAsync("PRIVATE-GROUP");
        await student.Http.DeleteAsync($"/api/groups/{group.Id}");
        await student.Http.LoginAsync(student.Email, "PRIVATE-typed-1");
        await admin.SetQuotaAsync(student.UserId, 7).OkAsync();
        await admin.BlockAsync(student.UserId).OkAsync();
        await admin.UnblockAsync(student.UserId).OkAsync();

        var entries = (await admin.AuditAsync($"userId={student.UserId}&pageSize=100")).Items.Reverse().ToList();

        entries.Select(e => (e.Action, e.Outcome, e.Actor?.Id, e.TargetType, e.TargetId)).Should().BeEquivalentTo(new (AuditAction, AuditOutcome, Guid?, AuditTarget, Guid)[]
        {
            (AuditAction.Register, AuditOutcome.Success, student.UserId, AuditTarget.User, student.UserId),
            (AuditAction.GenerateCards, AuditOutcome.Success, student.UserId, AuditTarget.GenerationJob, job.GetProperty("id").GetGuid()),
            (AuditAction.DeleteDocument, AuditOutcome.Success, student.UserId, AuditTarget.Document, document.Id),
            (AuditAction.DeleteDeck, AuditOutcome.Success, student.UserId, AuditTarget.Deck, deck.Id),
            (AuditAction.DeleteGroup, AuditOutcome.Success, student.UserId, AuditTarget.Group, group.Id),
            (AuditAction.SignIn, AuditOutcome.Denied, null, AuditTarget.User, student.UserId),
            (AuditAction.ChangeAiLimit, AuditOutcome.Success, admin.UserId, AuditTarget.User, student.UserId),
            (AuditAction.BlockUser, AuditOutcome.Success, admin.UserId, AuditTarget.User, student.UserId),
            (AuditAction.UnblockUser, AuditOutcome.Success, admin.UserId, AuditTarget.User, student.UserId),
        });
        entries.Single(e => e.Action == AuditAction.ChangeAiLimit).Should().BeEquivalentTo(
            new { Details = "AI cards per day: default → 7", Timestamp = _clock.UtcNow, TargetUser = new { DisplayName = "Олена", student.Email } },
            o => o.Using<DateTimeOffset>(c => c.Subject.Should().BeCloseTo(c.Expectation, TimeSpan.FromMilliseconds(1))).WhenTypeIs<DateTimeOffset>());

        (await admin.Http.GetStringAsync("/api/admin/audit?pageSize=100")).Should()
            .NotContain("PRIVATE").And.NotContain(AuthApi.Password).And.NotContain(StudyForgeApiFactory.AdminPassword)
            .And.NotContain(student.AccessToken).And.NotContain(student.RefreshCookie).And.NotContain(group.JoinCode!);
    }

    private static async Task WaitUntilIdleAsync(StudentClient student, Guid documentId)
    {
        for (var i = 0; i < 200; i++)
        {
            if ((await student.Http.GetStringAsync($"/api/documents/{documentId}")).Contains("\"Generating\"") is false)
            {
                return;
            }

            await Task.Delay(50);
        }
    }

    [Fact]
    public async Task TheSeededAdministrator_IsRecordedAsMadeByTheServer()
    {
        var admin = await StudentClient.AdminAsync(_api);

        var entry = (await admin.AuditAsync("action=Register")).Items.Should().ContainSingle().Subject;

        entry.Actor.Should().BeNull();
        entry.TargetUser!.Email.Should().Be(StudyForgeApiFactory.AdminEmail);
    }

    [Fact]
    public async Task TheLog_CanBeFilteredAndPaged_NewestFirst()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api);
        foreach (var (day, limit) in new[] { (8, 1), (9, 2), (10, 3) })
        {
            _clock.Set(new DateTimeOffset(2026, 12, day, 23, 59, 59, TimeSpan.Zero));
            await admin.SetQuotaAsync(student.UserId, limit).OkAsync();
        }

        async Task<IEnumerable<string>> Limits(string query) =>
            (await admin.AuditAsync("action=ChangeAiLimit&" + query)).Items.Select(e => e.Details!.Split(" → ")[1]);

        (await Limits(string.Empty)).Should().Equal("3", "2", "1");
        (await Limits("from=2026-12-09")).Should().Equal("3", "2");
        (await Limits("to=2026-12-09")).Should().Equal("2", "1");
        (await Limits("from=2026-12-09&to=2026-12-09")).Should().Equal("2");
        (await Limits("to=9999-12-31&from=0001-01-01")).Should().HaveCount(3);
        (await Limits("pageSize=2&page=2")).Should().Equal("1");
        (await Limits("outcome=Denied")).Should().BeEmpty();
        (await Limits($"userId={Guid.NewGuid()}")).Should().BeEmpty();
        (await admin.AuditAsync("pageSize=1")).Total.Should().BeGreaterThan(3);
    }

    [Theory]
    [InlineData("action=Nonsense")]
    [InlineData("outcome=Maybe")]
    [InlineData("userId=1")]
    [InlineData("from=yesterday")]
    [InlineData("page=0")]
    [InlineData("pageSize=1000")]
    public async Task WrongFilters_AreRefused(string query)
    {
        var admin = await StudentClient.AdminAsync(_api);

        (await admin.Http.GetAsync($"/api/admin/audit?{query}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NobodyCanChangeOrDeleteEntries()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api);
        var id = (await admin.AuditAsync()).Items[0].Id;
        var before = (await admin.AuditAsync()).Total;

        foreach (var client in new[] { admin, student })
        {
            foreach (var (method, path) in new[] { ("DELETE", "audit"), ("DELETE", $"audit/{id}"), ("PUT", $"audit/{id}"), ("PATCH", $"audit/{id}"), ("POST", "audit") })
            {
                (await client.Http.SendAsync(new HttpRequestMessage(new HttpMethod(method), $"/api/admin/{path}"))).StatusCode
                    .Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
            }
        }

        (await admin.AuditAsync()).Total.Should().Be(before);
    }

    /// <summary>The change and its entry are one transaction: if the entry cannot be written, the change does not happen either.</summary>
    [Fact]
    public async Task WithoutAnEntry_NothingChanges()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        using (var scope = _api.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>().Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER fail_audit BEFORE INSERT ON AuditEntries BEGIN SELECT RAISE(ABORT, 'no audit'); END");
        }

        (await admin.BlockAsync(student.UserId)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await admin.SetQuotaAsync(student.UserId, 3)).StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await student.Http.DeleteAsync($"/api/decks/{deck.Id}")).IsSuccessStatusCode.Should().BeFalse();

        (await admin.UserAsync(student.UserId)).Should().BeEquivalentTo(new { IsBlocked = false, DailyAiQuota = (int?)null });
        (await student.Http.GetAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.Http.RefreshAsync(student.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
