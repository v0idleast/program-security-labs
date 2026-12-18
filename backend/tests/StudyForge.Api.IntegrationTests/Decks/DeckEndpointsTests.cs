using System.Net;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Decks;
using StudyForge.Domain.Cards;

namespace StudyForge.Api.IntegrationTests.Decks;

public sealed class DeckEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    [Fact]
    public async Task Decks_RequireAuthentication()
    {
        var anonymous = factory.CreateClient();

        (await anonymous.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/cards/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_ReturnsDeckWithNormalisedValuesAndLocation()
    {
        var student = await StudentClient.RegisterAsync(factory);

        var response = await student.PostAsync("/api/decks", new SaveDeckRequest("  Cell biology ", " BIO-101 ", ["Exam", "exam", "Cells"]));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var deck = (await response.ReadAsync<DeckDto>())!;
        response.Headers.Location!.AbsolutePath.Should().Be($"/api/decks/{deck.Id}");
        deck.Title.Should().Be("Cell biology");
        deck.Subject.Should().Be("BIO-101");
        deck.Tags.Should().Equal("exam", "cells");
        deck.IsArchived.Should().BeFalse();
        deck.CardCount.Should().Be(0);
        deck.CardCounts.Should().HaveCount(Enum.GetValues<CardStatus>().Length).And.OnlyContain(p => p.Value == 0);
    }

    [Theory]
    [InlineData("", "title")]
    [InlineData("   ", "title")]
    public async Task Create_WithoutTitle_Returns400WithFieldError(string title, string field)
    {
        var student = await StudentClient.RegisterAsync(factory);

        var response = await student.PostAsync("/api/decks", new SaveDeckRequest(title, null, null));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadAsync<ValidationProblemDetails>();
        problem!.Errors.Keys.Should().Contain(k => k.Equals(field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Create_WithTooManyTags_Returns400ForTags()
    {
        var student = await StudentClient.RegisterAsync(factory);

        var response = await student.PostAsync("/api/decks", new SaveDeckRequest("T", null, [.. Enumerable.Range(1, 11).Select(i => $"t{i}")]));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("tags");
    }

    [Fact]
    public async Task FullLifecycle_UpdateArchiveUnarchiveDelete()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync("Draft title");

        var updated = await student.PutAsync($"/api/decks/{deck.Id}", new SaveDeckRequest("Chemistry", "CHEM", ["lab"]));
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.ReadAsync<DeckDto>())!.Title.Should().Be("Chemistry");

        (await student.PostAsync($"/api/decks/{deck.Id}/archive")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.GetAsync<List<DeckDto>>("/api/decks"))!.Should().NotContain(d => d.Id == deck.Id);
        (await student.GetAsync<List<DeckDto>>("/api/decks?archived=true"))!.Should().ContainSingle(d => d.Id == deck.Id);

        (await student.PostAsync($"/api/decks/{deck.Id}/archive")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PutAsync($"/api/decks/{deck.Id}", new SaveDeckRequest("x", null, null))).StatusCode.Should().Be(HttpStatusCode.Conflict);

        (await student.PostAsync($"/api/decks/{deck.Id}/unarchive")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.PostAsync($"/api/decks/{deck.Id}/unarchive")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.GetAsync<List<DeckDto>>("/api/decks"))!.Should().ContainSingle(d => d.Id == deck.Id);

        (await student.Http.DeleteAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await student.Http.GetAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task List_IsOrderedByLastChange()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var first = await student.CreateDeckAsync("First");
        var second = await student.CreateDeckAsync("Second");
        await student.PutAsync($"/api/decks/{first.Id}", new SaveDeckRequest("First, edited", null, null));

        var list = await student.GetAsync<List<DeckDto>>("/api/decks");

        list!.Select(d => d.Id).Should().Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task UnknownDeck_Returns404Problem()
    {
        var student = await StudentClient.RegisterAsync(factory);

        var response = await student.Http.GetAsync($"/api/decks/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }
}
