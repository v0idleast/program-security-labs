using System.Net;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;

namespace StudyForge.Api.IntegrationTests.Decks;

/// <summary>A second student must not be able to see or change anything of the first one.</summary>
public sealed class DataIsolationTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    [Fact]
    public async Task OtherStudentsDecksAndCards_AreInvisibleAndUntouchable()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var intruder = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync("Private deck");
        var card = await owner.CreateCardAsync(deck.Id, new BasicCardContent("Secret?", "Yes"));
        var intruderDeck = await intruder.CreateDeckAsync("Intruder deck");

        (await intruder.GetAsync<List<DeckDto>>("/api/decks"))!.Should().ContainSingle().Which.Id.Should().Be(intruderDeck.Id);
        (await intruder.GetAsync<List<DeckDto>>("/api/decks?archived=true"))!.Should().BeEmpty();

        var attempts = new Func<Task<HttpResponseMessage>>[]
        {
            () => intruder.Http.GetAsync($"/api/decks/{deck.Id}"),
            () => intruder.PutAsync($"/api/decks/{deck.Id}", new SaveDeckRequest("Hacked", null, null)),
            () => intruder.PostAsync($"/api/decks/{deck.Id}/archive"),
            () => intruder.PostAsync($"/api/decks/{deck.Id}/unarchive"),
            () => intruder.Http.DeleteAsync($"/api/decks/{deck.Id}"),
            () => intruder.Http.GetAsync($"/api/decks/{deck.Id}/cards"),
            () => intruder.PostAsync("/api/cards", new CreateCardRequest(deck.Id, new BasicCardContent("Q", "A"), null)),
            () => intruder.PostAsync("/api/cards/bulk-accept", new BulkAcceptRequest(deck.Id, null)),
            () => intruder.Http.GetAsync($"/api/cards/{card.Id}"),
            () => intruder.PutAsync($"/api/cards/{card.Id}", new UpdateCardRequest(new BasicCardContent("Hacked", "A"), null)),
            () => intruder.PostAsync($"/api/cards/{card.Id}/suspend"),
            () => intruder.PostAsync($"/api/cards/{card.Id}/accept"),
            () => intruder.PostAsync($"/api/cards/{card.Id}/reject"),
            () => intruder.Http.DeleteAsync($"/api/cards/{card.Id}"),
        };

        foreach (var attempt in attempts)
        {
            var response = await attempt();
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, "another user's resources must look non-existent");
        }

        var ownDeck = await owner.GetAsync<DeckDto>($"/api/decks/{deck.Id}");
        ownDeck!.Title.Should().Be("Private deck");
        ownDeck.IsArchived.Should().BeFalse();
        var ownCard = await owner.GetAsync<CardDto>($"/api/cards/{card.Id}");
        ownCard!.Front.Should().Be("Secret?");
        ownCard.Status.Should().Be(Domain.Cards.CardStatus.New);
    }

    [Fact]
    public async Task CardCannotBeMovedIntoAnotherStudentsDeckOrReadThroughIt()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var intruder = await StudentClient.RegisterAsync(factory);
        var ownerDeck = await owner.CreateDeckAsync();
        var intruderDeck = await intruder.CreateDeckAsync();
        var intruderCard = await intruder.CreateCardAsync(intruderDeck.Id, new BasicCardContent("Mine", "A"));

        (await owner.GetAsync<List<CardDto>>($"/api/decks/{ownerDeck.Id}/cards"))!.Should().BeEmpty();
        (await owner.Http.GetAsync($"/api/cards/{intruderCard.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
