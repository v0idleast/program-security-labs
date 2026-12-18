using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Admin;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Groups;
using StudyForge.Application.Quizzes;
using StudyForge.Application.Statistics;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Reliability;

/// <summary>Requests that arrive at the same moment, against a database file like the real one. None of them may end in a 500.</summary>
public sealed class SimultaneousRequestsTests : IDisposable
{
    private const int Rounds = 8;

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"studyforge-parallel-{Guid.NewGuid():N}.db");
    private readonly StudyForgeApiFactory _api;

    public SimultaneousRequestsTests()
    {
        _api = new StudyForgeApiFactory($"Data Source={_database}", null);
        _ = _api.Server; // started once, before several threads ask for it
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

    private static async Task<HttpResponseMessage[]> AtOnceAsync(params Func<Task<HttpResponseMessage>>[] calls)
    {
        using var start = new Barrier(calls.Length);
        return await Task.WhenAll(calls.Select(call => Task.Factory.StartNew(
            () =>
            {
                start.SignalAndWait();
                return call();
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default).Unwrap()));
    }

    private async Task<T> InDatabaseAsync<T>(Func<StudyForgeDbContext, Task<T>> query)
    {
        using var scope = _api.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>());
    }

    [Fact]
    public async Task OneRefreshToken_UsedTwiceAtOnce_GivesOneNewSession()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);

            var responses = await AtOnceAsync([.. Enumerable.Repeat(() => student.Http.RefreshAsync(student.RefreshCookie), 4)]);

            responses.Select(r => r.StatusCode).Should().BeEquivalentTo(
                [HttpStatusCode.OK, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized]);
            (await InDatabaseAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == student.UserId && t.RevokedAt == null))).Should().Be(1);
            var winner = responses.Single(r => r.IsSuccessStatusCode).RefreshCookieValue();
            (await student.Http.RefreshAsync(winner)).StatusCode.Should().Be(HttpStatusCode.OK, "a second tab is no theft");
        }
    }

    [Fact]
    public async Task SigningOutWhileAnotherTabRefreshes_LeavesNoSession()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);

            var responses = await AtOnceAsync(
                () => student.Http.RefreshAsync(student.RefreshCookie), () => student.Http.LogoutAsync(student.RefreshCookie));

            responses[1].StatusCode.Should().Be(HttpStatusCode.NoContent);
            (await InDatabaseAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == student.UserId && t.RevokedAt == null))).Should().Be(0);
        }
    }

    [Fact]
    public async Task BlockingWhileTheStudentRefreshes_LeavesNoSession_AlsoAfterUnblocking()
    {
        var admin = await StudentClient.AdminAsync(_api);
        for (var round = 0; round < Rounds; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);

            var responses = await AtOnceAsync(() => student.Http.RefreshAsync(student.RefreshCookie), () => admin.BlockAsync(student.UserId));

            responses[1].StatusCode.Should().Be(HttpStatusCode.OK);
            await admin.UnblockAsync(student.UserId).OkAsync();
            (await InDatabaseAsync(db => db.RefreshTokens.CountAsync(t => t.UserId == student.UserId && t.RevokedAt == null))).Should().Be(0);
            (await student.Http.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            if (responses[0].IsSuccessStatusCode)
            {
                (await student.Http.MeAsync((await responses[0].ReadAuthAsync()).AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            }
        }
    }

    [Fact]
    public async Task TheSameEmailRegisteredTwiceAtOnce_GivesOneAccount()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var email = AuthApi.UniqueEmail();

            var responses = await AtOnceAsync([.. Enumerable.Repeat(() => _api.CreateClient().RegisterAsync(email), 3)]);

            responses.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.Conflict]);
        }
    }

    [Fact]
    public async Task ReviewingQuizzingAndDeletingAtOnce_KeepsTheDatabaseConsistent()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);
            var deck = await student.CreateDeckAsync();
            var cards = new List<CardDto>();
            for (var i = 0; i < 4; i++)
            {
                cards.Add(await student.CreateCardAsync(deck.Id, new BasicCardContent($"q{i}", $"answer{i}")));
            }

            var quiz = (await (await student.PostAsync($"/api/decks/{deck.Id}/quizzes", new CreateQuizRequest(4))).ReadAsync<QuizDto>())!;

            var responses = await AtOnceAsync(
                () => student.PostAsync("/api/reviews", new { cardId = cards[0].Id, grade = 4, elapsedMs = 1 }),
                () => student.PostAsync("/api/reviews", new { cardId = cards[0].Id, grade = 1, elapsedMs = 1 }),
                () => student.PostAsync("/api/reviews", new { cardId = cards[1].Id, grade = 4, elapsedMs = 1 }),
                () => student.Http.DeleteAsync($"/api/cards/{cards[1].Id}"),
                () => student.Http.DeleteAsync($"/api/cards/{cards[1].Id}"),
                () => student.PutAsync($"/api/cards/{cards[2].Id}", new UpdateCardRequest(new BasicCardContent("new", "new"), null)),
                () => student.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest([])),
                () => student.PostAsync($"/api/quizzes/{quiz.Summary.Id}/submit", new SubmitQuizRequest([])),
                () => round % 2 == 0 ? student.Http.DeleteAsync($"/api/decks/{deck.Id}") : student.Http.GetAsync($"/api/decks/{deck.Id}"),
                () => student.PostAsync($"/api/decks/{deck.Id}/quizzes", new CreateQuizRequest(4)));

            foreach (var response in responses)
            {
                ((int)response.StatusCode).Should().BeLessThan(500, $"{response.RequestMessage!.Method} {response.RequestMessage.RequestUri}");
            }

            responses.Take(2).Count(r => r.IsSuccessStatusCode).Should().BeLessThanOrEqualTo(1, "one due card is reviewed once");
            if (round % 2 == 0)
            {
                (await InDatabaseAsync(db => db.Quizzes.CountAsync(
                    q => q.UserId == student.UserId && (q.DeckId != null || q.Status != Domain.Quizzes.QuizStatus.Graded)))).Should().Be(0, "only results outlive a deck");
                (await InDatabaseAsync(db => db.QuizQuestions.CountAsync(
                    x => db.Quizzes.Any(q => q.Id == x.QuizId && q.UserId == student.UserId)))).Should().Be(0, "no text outlives a deck");
            }
        }

        await using var connection = new SqliteConnection($"Data Source={_database}");
        await connection.OpenAsync();
        var check = connection.CreateCommand();
        check.CommandText = "SELECT count(*) FROM pragma_foreign_key_check";
        (await check.ExecuteScalarAsync()).Should().Be(0L);
    }

    [Fact]
    public async Task TheSameFileImportedAndADeckDeletedAtOnce_LeavesNoOrphans()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var student = await StudentClient.RegisterAsync(_api);
            var deck = await student.CreateDeckAsync();
            var csv = Encoding.UTF8.GetBytes("question,answer\n" + string.Join('\n', Enumerable.Range(0, 100).Select(i => $"q{i},a{i}")));
            Func<Task<HttpResponseMessage>> import = () => student.Http.PostAsync("/api/decks/import", new MultipartFormDataContent
            {
                { new ByteArrayContent(csv), "file", "cards.csv" }, { new StringContent(deck.Id.ToString()), "deckId" },
            });

            var responses = await AtOnceAsync(import, () => student.Http.DeleteAsync($"/api/decks/{deck.Id}"), import);

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
            (await InDatabaseAsync(db => db.Cards.CountAsync(c => c.DeckId == deck.Id))).Should().Be(0);
        }
    }

    [Fact]
    public async Task SharingLeavingBlockingAndCopyingAtOnce_NeverFails()
    {
        var admin = await StudentClient.AdminAsync(_api);
        for (var round = 0; round < Rounds; round++)
        {
            var (owner, member) = (await StudentClient.RegisterAsync(_api), await StudentClient.RegisterAsync(_api));
            var deck = await owner.CreateDeckAsync();
            await owner.CreateCardAsync(deck.Id, new BasicCardContent("q", "a"));
            var group = await owner.CreateGroupAsync("Group", member);
            (await owner.ShareAsync(group.Id, deck.Id)).EnsureSuccessStatusCode();

            var responses = await AtOnceAsync(
                () => member.CopyAsync(deck.Id),
                () => member.CopyAsync(deck.Id),
                () => admin.BlockAsync(owner.UserId),
                () => owner.Http.DeleteAsync($"/api/decks/{deck.Id}"),
                () => member.PostAsync($"/api/groups/{group.Id}/leave"),
                () => member.Http.GetAsync($"/api/groups/{group.Id}"));

            responses.Should().OnlyContain(r => (int)r.StatusCode < 500);
            responses.Take(2).Count(r => r.IsSuccessStatusCode).Should().BeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public async Task ReviewsAtOnce_AreAllCounted()
    {
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        var cards = new List<CardDto>();
        for (var i = 0; i < 12; i++)
        {
            cards.Add(await student.CreateCardAsync(deck.Id, new BasicCardContent($"q{i}", $"a{i}")));
        }

        var responses = await AtOnceAsync([.. cards.Select<CardDto, Func<Task<HttpResponseMessage>>>(c =>
            () => student.PostAsync("/api/reviews", new { cardId = c.Id, grade = 4, elapsedMs = 1 }))]);

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        (await student.GetAsync<StatsOverviewDto>("/api/stats/overview"))!.Reviews.Total.Should().Be(12);
    }
}
