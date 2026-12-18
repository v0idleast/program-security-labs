using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Domain.Cards;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Decks;

public sealed class CardEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    [Fact]
    public async Task CreateEachKind_RoundTripsContentThroughTheDatabase()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var basic = await student.CreateCardAsync(deck.Id, new BasicCardContent("What is a cell?", "The basic unit of life"), "Biology 101");
        var cloze = await student.CreateCardAsync(deck.Id, new ClozeCardContent("{{c1::Mitochondria}} produce {{c2::ATP::molecule}}."));
        var choice = await student.CreateCardAsync(deck.Id, new MultipleChoiceCardContent("2 + 2?", ["3", "4", "5"], 1));

        basic.Kind.Should().Be(CardKind.Basic);
        basic.Status.Should().Be(CardStatus.New);
        basic.Origin.Should().Be(CardOrigin.Manual);
        basic.Explanation.Should().Be("Biology 101");

        var reloaded = await student.GetAsync<CardDto>($"/api/cards/{cloze.Id}");
        reloaded!.Content.Should().Be(new ClozeCardContent("{{c1::Mitochondria}} produce {{c2::ATP::molecule}}."));
        reloaded.Front.Should().Be("[...] produce [molecule].");
        reloaded.Back.Should().Be("Mitochondria produce ATP.");

        var mc = (await student.GetAsync<CardDto>($"/api/cards/{choice.Id}"))!.Content.Should().BeOfType<MultipleChoiceCardContent>().Subject;
        mc.Options.Should().Equal("3", "4", "5");
        mc.CorrectIndex.Should().Be(1);

        var cards = await student.GetAsync<List<CardDto>>($"/api/decks/{deck.Id}/cards");
        cards!.Select(c => c.Id).Should().Equal(choice.Id, cloze.Id, basic.Id);
        var updatedDeck = await student.GetAsync<DeckDto>($"/api/decks/{deck.Id}");
        updatedDeck!.CardCount.Should().Be(3);
        updatedDeck.CardCounts[CardStatus.New].Should().Be(3);
    }

    [Fact]
    public async Task Create_SerialisesKindDiscriminatorAndEnumsAsNames()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        // Discriminator deliberately not first: the API accepts out-of-order "kind".
        var response = await student.Http.PostAsync("/api/cards", JsonContent.Create(new
        {
            deckId = deck.Id,
            content = new { question = "Q?", answer = "A", kind = "Basic" },
        }));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("\"kind\":\"Basic\"").And.Contain("\"status\":\"New\"").And.Contain("\"origin\":\"Manual\"");
    }

    [Theory]
    [InlineData("""{"kind":"Cloze","text":"no gaps here"}""", "text")]
    [InlineData("""{"kind":"Basic","question":"","answer":"A"}""", "question")]
    [InlineData("""{"kind":"MultipleChoice","question":"Q","options":["a","A"],"correctIndex":0}""", "options")]
    [InlineData("""{"kind":"MultipleChoice","question":"Q","options":["a","b"],"correctIndex":5}""", "correctIndex")]
    [InlineData("""{"kind":"MultipleChoice","question":"Q","correctIndex":0}""", "options")]
    public async Task Create_WithInvalidContent_Returns400WithFieldError(string contentJson, string field)
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await PostRawAsync(student, $$"""{"deckId":"{{deck.Id}}","content":{{contentJson}}}""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey(field);
    }

    [Fact]
    public async Task Create_WithoutKind_Returns400ForKind()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await PostRawAsync(student, $$$"""{"deckId":"{{{deck.Id}}}","content":{"question":"Q","answer":"A"}}""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("kind");
    }

    [Theory]
    [InlineData("""{"kind":"Essay","question":"Q"}""")]
    [InlineData("null")]
    public async Task Create_WithUnknownKindOrNoContent_Returns400(string contentJson)
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await PostRawAsync(student, $$"""{"deckId":"{{deck.Id}}","content":{{contentJson}}}""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_ChangesContentButNotKindOrStatus()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        await student.PostAsync($"/api/cards/{card.Id}/suspend");

        var response = await student.PutAsync($"/api/cards/{card.Id}", new UpdateCardRequest(new BasicCardContent("Q2", "A2"), "why"));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = (await response.ReadAsync<CardDto>())!;
        updated.Front.Should().Be("Q2");
        updated.Explanation.Should().Be("why");
        updated.Status.Should().Be(CardStatus.Suspended);

        var kindChange = await student.PutAsync($"/api/cards/{card.Id}", new UpdateCardRequest(new ClozeCardContent("{{c1::x}}"), null));
        kindChange.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await kindChange.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("kind");
    }

    [Fact]
    public async Task SuspendUnsuspend_AndInvalidTransitions_Return409()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));

        (await student.PostAsync($"/api/cards/{card.Id}/accept")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PostAsync($"/api/cards/{card.Id}/unsuspend")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var suspended = await student.PostAsync($"/api/cards/{card.Id}/suspend");
        (await suspended.ReadAsync<CardDto>())!.Status.Should().Be(CardStatus.Suspended);
        (await student.PostAsync($"/api/cards/{card.Id}/suspend")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var restored = await student.PostAsync($"/api/cards/{card.Id}/unsuspend");
        (await restored.ReadAsync<CardDto>())!.Status.Should().Be(CardStatus.New);
    }

    [Fact]
    public async Task Drafts_CanBeAcceptedRejectedAndFiltered()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var drafts = await SeedDraftsAsync(deck.Id, 4);

        (await student.GetAsync<List<CardDto>>($"/api/decks/{deck.Id}/cards?status=Draft"))!.Should().HaveCount(4);

        (await (await student.PostAsync($"/api/cards/{drafts[0]}/accept")).ReadAsync<CardDto>())!.Status.Should().Be(CardStatus.New);
        (await (await student.PostAsync($"/api/cards/{drafts[1]}/reject")).ReadAsync<CardDto>())!.Status.Should().Be(CardStatus.Rejected);
        (await student.PutAsync($"/api/cards/{drafts[1]}", new UpdateCardRequest(new BasicCardContent("x", "y"), null)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        var bulk = await student.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(deck.Id, [drafts[1], drafts[2], Guid.NewGuid()]));
        (await bulk.ReadAsync<BulkAcceptResult>())!.Accepted.Should().Be(1, "rejected and unknown ids are skipped");

        var all = await student.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(deck.Id, null));
        (await all.ReadAsync<BulkAcceptResult>())!.Accepted.Should().Be(1);

        var counts = (await student.GetAsync<DeckDto>($"/api/decks/{deck.Id}"))!.CardCounts;
        counts[CardStatus.New].Should().Be(3);
        counts[CardStatus.Rejected].Should().Be(1);
        counts[CardStatus.Draft].Should().Be(0);
    }

    [Fact]
    public async Task ArchivedDeck_IsReadOnlyForCards()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        await student.PostAsync($"/api/decks/{deck.Id}/archive");

        (await student.PostAsync("/api/cards", new CreateCardRequest(deck.Id, new BasicCardContent("Q", "A"), null)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PutAsync($"/api/cards/{card.Id}", new UpdateCardRequest(new BasicCardContent("Q", "B"), null)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PostAsync($"/api/cards/{card.Id}/suspend")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.Http.DeleteAsync($"/api/cards/{card.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.Http.GetAsync($"/api/cards/{card.Id}")).StatusCode.Should().Be(HttpStatusCode.OK, "archived cards stay readable");
    }

    [Fact]
    public async Task DeletingCardOrDeck_RemovesCards()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var first = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q1", "A"));
        var second = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q2", "A"));

        (await student.Http.DeleteAsync($"/api/cards/{first.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await student.Http.GetAsync($"/api/cards/{first.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await student.Http.DeleteAsync($"/api/decks/{deck.Id}");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        db.Cards.Any(c => c.Id == second.Id).Should().BeFalse("cards are deleted with their deck");
    }

    private static Task<HttpResponseMessage> PostRawAsync(StudentClient student, string json) =>
        student.Http.PostAsync("/api/cards", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

    private async Task<List<Guid>> SeedDraftsAsync(Guid deckId, int count)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        var cards = Enumerable.Range(1, count)
            .Select(i => BasicCard.Create(deckId, CardOrigin.Ai, $"Generated {i}?", "Answer", null, DateTimeOffset.UtcNow))
            .ToList();
        db.Cards.AddRange(cards);
        await db.SaveChangesAsync();
        return [.. cards.Select(c => c.Id)];
    }
}
