using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Generation;
using StudyForge.Application.Quizzes;

namespace StudyForge.Api.IntegrationTests.Security;

/// <summary>
/// Goes through every route the server really has, so a new endpoint without protection fails here until somebody decides what it may do.
/// </summary>
public sealed class EveryEndpointTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private static readonly string[] Anonymous = ["POST api/auth/register", "POST api/auth/login", "POST api/auth/login/two-factor", "POST api/auth/refresh", "POST api/auth/logout"];

    /// <summary>Routes about the caller alone: there is no id of somebody else's object in them.</summary>
    private static readonly string[] OwnDataOnly =
    [
        "GET api/auth/me", "POST api/auth/password", "GET api/auth/two-factor", "POST api/auth/two-factor/setup", "POST api/auth/two-factor/enable",
        "POST api/auth/two-factor/disable", "POST api/auth/two-factor/recovery-codes",
        "GET api/decks", "POST api/decks", "GET api/groups", "POST api/groups", "POST api/groups/join", "GET api/ai/status",
        // With the id in the body or the query; tested by ForeignIdsInBodiesAndQueries.
        "POST api/cards", "POST api/cards/bulk-accept", "GET api/reviews/due", "POST api/reviews", "POST api/decks/import",
        "GET api/stats/overview", "GET api/stats/heatmap", "GET api/stats/weak-topics",
    ];

    private List<(string Method, string Route, ControllerActionDescriptor Action, Endpoint Endpoint)> Endpoints()
    {
        _ = factory.Server;
        return [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .Select(e => (
                e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single(),
                System.Text.RegularExpressions.Regex.Replace(e.RoutePattern.RawText!, ":[a-z]+", string.Empty),
                e.Metadata.GetMetadata<ControllerActionDescriptor>()!,
                (Endpoint)e))];
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient http, string method, string url)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/" + url);
        if (method is "POST" or "PUT")
        {
            request.Content = url.EndsWith("/documents", StringComparison.Ordinal) || url.EndsWith("/import", StringComparison.Ordinal)
                ? new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes("some lecture text")), "file", "a.txt" } }
                : new StringContent(Body(url), Encoding.UTF8, "application/json");
        }

        return (await http.SendAsync(request)).StatusCode;
    }

    /// <summary>A body that passes validation, so that a 400 cannot hide a missing ownership check.</summary>
    private static string Body(string url) => url switch
    {
        _ when url.EndsWith("/generate", StringComparison.Ordinal) => """{"count":1,"kinds":["Basic"],"generator":"RuleBased"}""",
        _ when url.EndsWith("/quizzes", StringComparison.Ordinal) => """{"count":1}""",
        _ when url.EndsWith("/text", StringComparison.Ordinal) => """{"title":"t","text":"A pasted text that is long enough."}""",
        _ when url.Contains("/answers/", StringComparison.Ordinal) => """{"values":["x"]}""",
        _ when url.StartsWith("api/cards/", StringComparison.Ordinal) => """{"content":{"kind":"Basic","question":"q","answer":"a"}}""",
        _ when url.StartsWith("api/decks/", StringComparison.Ordinal) => """{"title":"Hacked"}""",
        _ when url.StartsWith("api/groups/", StringComparison.Ordinal) => $$"""{"name":"Hacked","deckId":"{{Guid.NewGuid()}}"}""",
        _ when url.EndsWith("/quota", StringComparison.Ordinal) => """{"dailyAiQuota":1000}""",
        _ => "{}",
    };

    private static string Fill(string route, params (string Name, Guid Value)[] values)
    {
        foreach (var (name, value) in values)
        {
            route = route.Replace($"{{{name}}}", value.ToString(), StringComparison.Ordinal);
        }

        return System.Text.RegularExpressions.Regex.Replace(route, @"\{\w+\}", _ => Guid.NewGuid().ToString());
    }

    [Fact]
    public async Task WithoutSignIn_OnlyTheSignInEndpointsAnswer()
    {
        var http = factory.CreateClient();
        var endpoints = Endpoints();
        endpoints.Should().HaveCountGreaterThan(60);

        foreach (var (method, route, _, endpoint) in endpoints)
        {
            var isAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            isAnonymous.Should().Be(Anonymous.Contains($"{method} {route}"), $"{method} {route}");
            if (!isAnonymous)
            {
                (await SendAsync(http, method, Fill(route))).Should().Be(HttpStatusCode.Unauthorized, $"{method} {route}");
            }
        }
    }

    [Fact]
    public async Task AdministrationIsClosedToStudents()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var admin = Endpoints().Where(e => e.Route.StartsWith("api/admin", StringComparison.Ordinal)).ToList();
        admin.Should().HaveCount(9);

        foreach (var (method, route, _, _) in admin)
        {
            (await SendAsync(student.Http, method, Fill(route, ("id", student.UserId)))).Should().Be(HttpStatusCode.Forbidden, $"{method} {route}");
        }
    }

    /// <summary>
    /// Every route with an id is called by another student, by an administrator and with the real ids of existing objects. The answer is 404,
    /// so it does not even tell that the object exists, and afterwards everything is still there.
    /// </summary>
    [Fact]
    public async Task ObjectsOfAnotherStudent_LookNonExistent()
    {
        var owner = await StudentClient.RegisterAsync(factory, "Owner");
        var deck = await owner.CreateDeckAsync("Private");
        var card = await owner.CreateCardAsync(deck.Id, new BasicCardContent("Secret?", "Yes"));
        var document = await owner.UploadOkAsync(deck.Id, "notes.txt", Encoding.UTF8.GetBytes("# Cells\n\nOsmosis is the diffusion of water through a membrane."));
        await owner.WaitUntilProcessedAsync(document.Id);
        var job = (await (await owner.PostAsync($"/api/documents/{document.Id}/generate", new { count = 1, kinds = new[] { "Basic" }, generator = "RuleBased" }))
            .ReadAsync<GenerationJobDto>())!;
        var quiz = (await (await owner.PostAsync($"/api/decks/{deck.Id}/quizzes", new CreateQuizRequest(1))).ReadAsync<QuizDto>())!;
        var group = await owner.CreateGroupAsync("Private group");
        (await owner.ShareAsync(group.Id, deck.Id)).EnsureSuccessStatusCode();

        var routes = Endpoints()
            .Where(e => !e.Route.StartsWith("api/admin", StringComparison.Ordinal)
                        && !Anonymous.Contains($"{e.Method} {e.Route}") && !OwnDataOnly.Contains($"{e.Method} {e.Route}"))
            .ToList();
        routes.Should().OnlyContain(e => e.Route.Contains('{'), "a new route without an id must be added to OwnDataOnly after checking it");

        foreach (var intruder in new[] { await StudentClient.RegisterAsync(factory, "Intruder"), await StudentClient.AdminAsync(factory) })
        {
            foreach (var (method, route, _, _) in routes)
            {
                var id = route.Split('/')[1] switch
                {
                    "decks" => deck.Id,
                    "cards" => card.Id,
                    "documents" => document.Id,
                    "generation-jobs" => job.Id,
                    "quizzes" => quiz.Summary.Id,
                    "groups" => group.Id,
                    var other => throw new InvalidOperationException($"Which object does 'api/{other}' need?"),
                };
                var url = Fill(route, ("id", id), ("deckId", deck.Id), ("userId", owner.UserId), ("questionId", quiz.Questions[0].Id));

                (await SendAsync(intruder.Http, method, url)).Should().Be(HttpStatusCode.NotFound, $"{method} {route}");
            }
        }

        (await owner.GetAsync<Application.Decks.DeckDto>($"/api/decks/{deck.Id}"))!.Title.Should().Be("Private");
        (await owner.GetAsync<CardDto>($"/api/cards/{card.Id}"))!.Front.Should().Be("Secret?");
        (await owner.GetAsync<QuizDto>($"/api/quizzes/{quiz.Summary.Id}"))!.Summary.Status.Should().Be(Domain.Quizzes.QuizStatus.InProgress);
        (await owner.GroupAsync(group.Id)).Name.Should().Be("Private group");
    }

    [Fact]
    public async Task ForeignIdsInBodiesAndQueries_LookNonExistentToo()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync();
        var card = await owner.CreateCardAsync(deck.Id, new BasicCardContent("Secret?", "Yes"));
        var intruder = await StudentClient.RegisterAsync(factory);
        var import = new MultipartFormDataContent
        {
            { new ByteArrayContent(Encoding.UTF8.GetBytes("question,answer\nq,a")), "file", "a.csv" },
            { new StringContent(deck.Id.ToString()), "deckId" },
        };

        foreach (var response in new[]
        {
            await intruder.PostAsync("/api/cards", new CreateCardRequest(deck.Id, new BasicCardContent("q", "a"), null)),
            await intruder.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(deck.Id, null)),
            await intruder.Http.GetAsync($"/api/reviews/due?deckId={deck.Id}"),
            await intruder.PostAsync("/api/reviews", new { cardId = card.Id, grade = 4, elapsedMs = 1 }),
            await intruder.Http.PostAsync("/api/decks/import", import),
            await intruder.Http.GetAsync($"/api/stats/overview?deckId={deck.Id}"),
            await intruder.Http.GetAsync($"/api/stats/heatmap?deckId={deck.Id}"),
            await intruder.Http.GetAsync($"/api/stats/weak-topics?deckId={deck.Id}"),
        })
        {
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, response.RequestMessage!.RequestUri!.ToString());
        }
    }
}
