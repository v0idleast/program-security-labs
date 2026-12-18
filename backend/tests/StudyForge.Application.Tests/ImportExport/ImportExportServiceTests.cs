using System.Text;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Application.ImportExport;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Tests.ImportExport;

public sealed class ImportExportServiceTests
{
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryCards _cards = new();
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly ImportExportService _service;

    public ImportExportServiceTests() => _service = new ImportExportService(
        _decks, _cards, [new JsonDeckExporter(), new CsvDeckExporter()], [new JsonDeckImporter(), new CsvDeckImporter()], _user, _clock);

    private Deck NewDeck(Guid? owner = null, string title = "Biology")
    {
        var deck = Deck.Create(owner ?? _user.Id, title, null, null, _clock.UtcNow);
        _decks.Add(deck);
        return deck;
    }

    private Card NewCard(Deck deck, string question, CardOrigin origin = CardOrigin.Manual)
    {
        var card = BasicCard.Create(deck.Id, origin, question, "A", null, _clock.UtcNow);
        _cards.Add(card);
        return card;
    }

    private Task<ImportResultDto> ImportAsync(string text, string name = "cards.csv", Guid? deckId = null, string? title = null, bool dryRun = false)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return _service.ImportAsync(new ImportRequest(new UploadedFile(name, bytes.Length, new MemoryStream(bytes)), deckId, title, dryRun), default);
    }

    private async Task<string> RefusalAsync(string text, string name = "cards.csv", Guid? deckId = null)
    {
        var refused = await FluentActions.Awaiting(() => ImportAsync(text, name, deckId)).Should().ThrowAsync<RequestValidationException>();
        _decks.Saves.Should().Be(0, "a refused file changes nothing");
        return refused.Which.Errors["file"].Single();
    }

    [Fact]
    public async Task Import_SavesValidCardsOnce_AndReportsTheRest()
    {
        var result = await ImportAsync("question,answer\nQ1,A\nQ2,\nq1 ,  a\nQ3,A", "Мої картки.csv");

        result.Should().BeEquivalentTo(new { DryRun = false, DeckTitle = "Мої картки", Cards = 2, Duplicates = 1, Invalid = 1, Drafts = 0 });
        result.Problems.Should().ContainSingle().Which.Position.Should().Be("Row 3");
        result.Preview.Select(p => p.Front).Should().Equal("Q1", "Q3");
        _decks.Saves.Should().Be(1, "everything is saved in one transaction");
        _decks.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Id = result.DeckId!.Value, OwnerId = _user.Id, IsCopy = false });
        _cards.Items.Should().OnlyContain(c => c.DeckId == result.DeckId && c.Status == CardStatus.New).And.BeInAscendingOrder(c => c.CreatedAt);
    }

    [Fact]
    public async Task ADryRun_TellsTheSameButSavesNothing()
    {
        var result = await ImportAsync("question,answer\nQ1,A\nQ2,\nQ1,A", dryRun: true);

        result.Should().BeEquivalentTo(new { DryRun = true, DeckId = (Guid?)null, DeckTitle = "cards", Cards = 1, Duplicates = 1, Invalid = 1 });
        _decks.Items.Should().BeEmpty();
        _cards.Items.Should().BeEmpty();
        _decks.Saves.Should().Be(0);
    }

    [Fact]
    public async Task ImportIntoADeck_SkipsCardsItAlreadyHas_ButNotRejectedOnes()
    {
        var deck = NewDeck();
        NewCard(deck, "Known");
        NewCard(deck, "Rejected", CardOrigin.Ai).Reject(_clock.UtcNow);

        var result = await ImportAsync("question,answer\nknown,a\nRejected,A\nNew,A", deckId: deck.Id, title: "ignored");

        result.Should().BeEquivalentTo(new { DeckId = deck.Id, DeckTitle = "Biology", Cards = 2, Duplicates = 1 });
        _decks.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task ImportingTheSameFileAgain_AddsNothing()
    {
        var deck = NewDeck();
        NewCard(deck, "Q");

        (await RefusalAsync("question,answer\nQ,A", deckId: deck.Id)).Should().Contain("no new cards");
        (await ImportAsync("question,answer\nQ,A", deckId: deck.Id, dryRun: true)).Should().BeEquivalentTo(new { Cards = 0, Duplicates = 1 });
    }

    [Theory]
    [InlineData("x", "deck.xlsx", ".json or .csv")]
    [InlineData("x", "deck", ".json or .csv")]
    [InlineData("x", "deck.csv.exe", ".json or .csv")]
    [InlineData("", "deck.csv", "empty")]
    [InlineData("question,answer\n", "deck.csv", "no cards")]
    [InlineData("question,answer\nQ,\n,A", "deck.csv", "None of the cards")]
    [InlineData("{", "deck.json", "valid JSON")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":1,\"deck\":{\"title\":\"T\"},\"cards\":[]}", "deck.json", "no cards")]
    public async Task UnusableFiles_AreRefused(string text, string name, string message) =>
        (await RefusalAsync(text, name)).Should().Contain(message);

    [Fact]
    public async Task TooLargeFiles_AreRefusedWithoutReading()
    {
        var request = new ImportRequest(new UploadedFile("a.csv", ImportExportService.MaxFileBytes + 1, Stream.Null), null, null, false);

        (await _service.Invoking(s => s.ImportAsync(request, default)).Should().ThrowAsync<RequestValidationException>())
            .Which.Errors["file"].Should().Equal(ImportExportService.TooLargeMessage);
    }

    [Theory]
    [InlineData("Own title", "Own title")]
    [InlineData(" ", "From file")]
    [InlineData(null, "From file")]
    public async Task TheTitle_IsChosenByTheStudentOrTheFile(string? title, string expected)
    {
        const string file = """{"format":"studyforge-deck","version":1,"deck":{"title":"From file","subject":"S","tags":["X","x"]},"cards":[{"kind":"Basic","question":"Q","answer":"A"}]}""";

        (await ImportAsync(file, "a.json", title: title)).DeckTitle.Should().Be(expected);
        _decks.Items.Single().Should().BeEquivalentTo(new { Subject = "S", Tags = new[] { "x" } });
    }

    [Fact]
    public async Task AFileNameTooLongForATitle_IsCut() =>
        (await ImportAsync("question,answer\nQ,A", new string('a', 150) + ".csv")).DeckTitle.Should().HaveLength(Deck.TitleMaxLength);

    [Fact]
    public async Task BadDeckDetails_AreRefused()
    {
        await FluentActions.Awaiting(() => ImportAsync("question,answer\nQ,A", title: new string('t', 101))).Should().ThrowAsync<DomainValidationException>();
        _decks.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task DecksOfOthers_AreNotFound()
    {
        var foreign = NewDeck(Guid.NewGuid());

        await FluentActions.Awaiting(() => ImportAsync("question,answer\nQ,A", deckId: foreign.Id)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Awaiting(() => ImportAsync("question,answer\nQ,A", deckId: foreign.Id, dryRun: true)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Awaiting(() => _service.ExportAsync(foreign.Id, DeckFileFormat.Json, default)).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task AnArchivedDeck_CanBeExportedButNotImportedInto()
    {
        var deck = NewDeck();
        deck.Archive(_clock.UtcNow);

        await FluentActions.Awaiting(() => ImportAsync("question,answer\nQ,A", deckId: deck.Id)).Should().ThrowAsync<InvalidStateTransitionException>();
        (await _service.ExportAsync(deck.Id, DeckFileFormat.Json, default)).FileName.Should().Be("Biology.json");
    }

    [Fact]
    public async Task Export_LeavesRejectedCardsOutAndNamesTheFileSafely()
    {
        var deck = NewDeck(title: "../Органічна/хімія: \"1\"");
        NewCard(deck, "Kept");
        NewCard(deck, "Thrown away", CardOrigin.Ai).Reject(_clock.UtcNow);

        var file = await _service.ExportAsync(deck.Id, DeckFileFormat.Csv, default);

        file.FileName.Should().EndWith(".csv").And.NotContainAny("/", "\\", "\"", ":", "..");
        Encoding.UTF8.GetString(file.Content).Should().Contain("Kept").And.NotContain("Thrown away");
    }

    [Fact]
    public async Task AnExportedDeck_CanBeImportedAgain()
    {
        var deck = NewDeck();
        NewCard(deck, "Питання?");
        NewCard(deck, "Draft", CardOrigin.Ai);
        foreach (var format in Enum.GetValues<DeckFileFormat>())
        {
            var file = await _service.ExportAsync(deck.Id, format, default);

            var result = await _service.ImportAsync(new ImportRequest(new UploadedFile(file.FileName, file.Content.Length, new MemoryStream(file.Content)), null, null, false), default);

            result.Should().BeEquivalentTo(new { DeckTitle = "Biology", Cards = 2, Drafts = 1, Invalid = 0, Duplicates = 0 });
        }
    }
}
