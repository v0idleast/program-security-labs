using System.Net;
using Microsoft.Data.Sqlite;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Domain.Auditing;

namespace StudyForge.Api.IntegrationTests.Admin;

/// <summary>Administration under simultaneous requests, against a database file like the real one.</summary>
public sealed class AdminConcurrencyTests : IDisposable
{
    private const string SecondEmail = "second@studyforge.test";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"studyforge-admin-{Guid.NewGuid():N}.db");
    private readonly StudyForgeApiFactory _api;

    public AdminConcurrencyTests()
    {
        // A second administrator is made the way an operator makes one: another SeedAdmin setting at the next start.
        using (var first = Api(new Dictionary<string, string> { ["SeedAdmin:Email"] = SecondEmail }))
        {
            first.CreateClient();
        }

        _api = Api(null);
    }

    public void Dispose()
    {
        _api.Dispose();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _database, _database + "-wal", _database + "-shm" })
        {
            File.Delete(file);
        }
    }

    private StudyForgeApiFactory Api(Dictionary<string, string>? settings) => new($"Data Source={_database}", null, settings);

    private Task<StudentClient> SecondAdminAsync() => StudentClient.SignInAsync(_api, SecondEmail, StudyForgeApiFactory.AdminPassword);

    private static async Task<HttpStatusCode[]> AllAtOnce(params Func<Task<HttpResponseMessage>>[] calls) =>
        await Task.WhenAll(calls.Select(call => Task.Run(() => call().StatusAsync())));

    [Fact]
    public async Task TwoAdministratorsBlockingEachOther_LeaveOne()
    {
        for (var round = 0; round < 15; round++)
        {
            var a = await StudentClient.AdminAsync(_api);
            var b = await SecondAdminAsync();

            var results = await AllAtOnce(() => a.BlockAsync(b.UserId), () => b.BlockAsync(a.UserId));

            results.Should().ContainSingle(r => r == HttpStatusCode.OK);
            results.Should().ContainSingle(r => r == HttpStatusCode.Forbidden || r == HttpStatusCode.Unauthorized, "the other one is no administrator any more");
            var (winner, loser) = results[0] == HttpStatusCode.OK ? (a, b) : (b, a);
            (await winner.UsersAsync("role=Admin&blocked=false")).Items.Select(u => u.Id).Should().Equal(winner.UserId);
            await winner.UnblockAsync(loser.UserId).OkAsync();
        }
    }

    [Fact]
    public async Task ManyBlocksAtOnce_NeverRemoveTheLastAdministrator()
    {
        var a = await StudentClient.AdminAsync(_api);
        var b = await SecondAdminAsync();

        await AllAtOnce([.. Enumerable.Range(0, 12).Select<int, Func<Task<HttpResponseMessage>>>(i => (i % 4) switch
        {
            0 => () => a.BlockAsync(b.UserId),
            1 => () => b.BlockAsync(a.UserId),
            2 => () => a.BlockAsync(a.UserId),
            _ => () => b.BlockAsync(b.UserId),
        })]);

        var left = (await a.Http.GetAsync("/api/admin/users")).IsSuccessStatusCode ? a : b;
        (await left.UsersAsync("role=Admin&blocked=false")).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task ADoubleClick_BlocksOnceAndIsRecordedOnce()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api);

        var results = await AllAtOnce([.. Enumerable.Repeat<Func<Task<HttpResponseMessage>>>(() => admin.BlockAsync(student.UserId), 6)]);

        results.Should().OnlyContain(r => r == HttpStatusCode.OK);
        (await admin.AuditAsync($"action=BlockUser&userId={student.UserId}")).Total.Should().Be(1);
    }

    [Fact]
    public async Task SigningInWhileBeingBlocked_LeavesNoUsableSession()
    {
        var admin = await StudentClient.AdminAsync(_api);
        for (var round = 0; round < 10; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);
            await student.Http.LoginAsync(student.Email, "wrong-password-1"); // so that signing in also writes the account row

            HttpResponseMessage? login = null, refresh = null;
            await AllAtOnce(
                () => admin.BlockAsync(student.UserId),
                async () => login = await student.Http.LoginAsync(student.Email),
                async () => refresh = await student.Http.RefreshAsync(student.RefreshCookie));

            login!.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Forbidden);
            refresh!.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
            (await admin.UserAsync(student.UserId)).IsBlocked.Should().BeTrue("a sign-in must not undo the blocking");
            foreach (var response in new[] { login!, refresh! }.Where(r => r.IsSuccessStatusCode))
            {
                (await student.Http.MeAsync((await response.ReadAuthAsync()).AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }

            await admin.UnblockAsync(student.UserId).OkAsync();
            foreach (var response in new[] { login!, refresh! }.Where(r => r.IsSuccessStatusCode))
            {
                (await student.Http.RefreshAsync(response.RefreshCookieValue())).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "also after unblocking");
            }
        }
    }

    [Fact]
    public async Task ManySignInsAtOnce_DoNotDisturbEachOther()
    {
        var student = await StudentClient.RegisterAsync(_api);
        await student.Http.LoginAsync(student.Email, "wrong-password-1");

        var right = await AllAtOnce([.. Enumerable.Repeat<Func<Task<HttpResponseMessage>>>(() => student.Http.LoginAsync(student.Email), 6)]);
        var wrong = await AllAtOnce([.. Enumerable.Repeat<Func<Task<HttpResponseMessage>>>(() => student.Http.LoginAsync(student.Email, "wrong-password-1"), 8)]);

        right.Should().OnlyContain(r => r == HttpStatusCode.OK);
        wrong.Should().OnlyContain(r => r == HttpStatusCode.Unauthorized);
        (await student.Http.LoginAsync(student.Email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "simultaneous wrong passwords count towards the lockout");
    }

    [Fact]
    public async Task ARefusedChange_IsRecordedAsRefused()
    {
        var a = await StudentClient.AdminAsync(_api);
        var b = await SecondAdminAsync();
        await a.BlockAsync(a.UserId);
        await a.BlockAsync(b.UserId).OkAsync();

        var entries = (await a.AuditAsync("action=BlockUser")).Items;

        entries.Select(e => (e.Outcome, e.TargetId)).Should().Equal((AuditOutcome.Success, b.UserId), (AuditOutcome.Denied, a.UserId));
        entries.Should().OnlyContain(e => e.Actor!.Id == a.UserId);
    }
}
