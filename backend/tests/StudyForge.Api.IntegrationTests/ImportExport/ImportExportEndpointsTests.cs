using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Groups;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.ImportExport;
using StudyForge.Application.Reviews;
using StudyForge.Domain.Cards;

namespace StudyForge.Api.IntegrationTests.ImportExport;

public sealed class ImportExportEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private static Task<HttpResponseMessage> ImportAsync(
        StudentClient student, byte[] content, string fileName = "cards.csv", Guid? deckId = null, bool dryRun = false, string? title = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName }, { new StringContent(dryRun ? "true" : "false"), "dryRun" } };
        if (deckId is { } id)
        {
            form.Add(new StringContent(id.ToString()), "deckId");
        }

        if (title is not null)
        {
            form.Add(new StringContent(title), "title");
        }

        return student.Http.PostAsync("/api/decks/import", form);
    }

    private static byte[] Csv(params string[] rows) => Encoding.UTF8.GetBytes("question,answer\n" + string.Join('\n', rows));

    private static async Task<string> FileErrorAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        return (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors["file"].Single();
    }

    [Theory]
    [InlineData("json", "application/json")]
    [InlineData("csv", "text/csv")]
    public async Task ADeck_GoesOutAndComesBack(string format, string mediaType)
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync("Хімія «атом»", "Наука", "іспит");
        await owner.CreateCardAsync(deck.Id, new BasicCardContent("Що таке йон?", "Заряджена частинка"), "Від грецького «ion»");
        await owner.CreateCardAsync(deck.Id, new ClozeCardContent("Water is {{c1::H2O}}."));
        await owner.CreateCardAsync(deck.Id, new MultipleChoiceCardContent("=2+2?", ["-3", "4"], 1));

        var export = await owner.Http.GetAsync($"/api/decks/{deck.Id}/export?format={format}");

        export.StatusCode.Should().Be(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.Should().Be(mediaType);
        export.Content.Headers.ContentDisposition.Should().BeEquivalentTo(new { DispositionType = "attachment", FileNameStar = $"Хімія «атом».{format}" });
        export.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        var bytes = await export.Content.ReadAsByteArrayAsync();
        Encoding.UTF8.GetString(bytes).Should().NotContain(owner.Email).And.NotContain(owner.UserId.ToString()).And.NotContain(deck.Id.ToString());

        var receiver = await StudentClient.RegisterAsync(factory);
        var import = await ImportAsync(receiver, bytes, $"Хімія «атом».{format}");

        import.StatusCode.Should().Be(HttpStatusCode.Created);
        var result = (await import.ReadAsync<ImportResultDto>())!;
        result.Should().BeEquivalentTo(new { DryRun = false, Cards = 3, Duplicates = 0, Invalid = 0 });
        import.Headers.Location!.ToString().Should().Be($"/api/decks/{result.DeckId}");
        var copy = (await receiver.GetAsync<DeckDto>($"/api/decks/{result.DeckId}"))!;
        copy.Title.Should().Be("Хімія «атом»");
        copy.IsCopy.Should().BeFalse();
        copy.Tags.Should().Equal(format == "json" ? ["іспит"] : []);

        var sent = await owner.GetAsync<List<CardDto>>($"/api/decks/{deck.Id}/cards");
        var received = await receiver.GetAsync<List<CardDto>>($"/api/decks/{result.DeckId}/cards");
        received!.Select(c => (c.Front, c.Back, c.Explanation, c.Kind, c.Status)).Should().Equal(sent!.Select(c => (c.Front, c.Back, c.Explanation, c.Kind, c.Status)));
        (await receiver.GetAsync<ReviewQueueDto>($"/api/reviews/due?deckId={result.DeckId}"))!.Cards.Should().HaveCount(3, "imported cards can be studied");
        received!.Select(c => c.Id).Should().NotIntersectWith(sent!.Select(c => c.Id));
    }

    [Fact]
    public async Task LearningProgress_IsNotExported()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var card = await student.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        await student.PostAsync("/api/reviews", new { cardId = card.Id, grade = 5, elapsedMs = 100 });

        var bytes = await student.Http.GetByteArrayAsync($"/api/decks/{deck.Id}/export?format=json");
        var copy = (await (await ImportAsync(student, bytes, "a.json")).ReadAsync<ImportResultDto>())!;

        (await student.GetAsync<List<CardDto>>($"/api/decks/{copy.DeckId}/cards"))!.Single().Status.Should().Be(CardStatus.New);
        (await student.GetAsync<CardDto>($"/api/cards/{card.Id}"))!.Status.Should().Be(CardStatus.Learning, "the exported deck stays as it was");
    }

    [Fact]
    public async Task Import_CanBeCheckedFirst()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        await student.CreateCardAsync(deck.Id, new BasicCardContent("Q1", "A"));
        var file = Csv("Q1,A", "Q2,A", "Q3,");

        var check = await ImportAsync(student, file, deckId: deck.Id, dryRun: true);
        check.StatusCode.Should().Be(HttpStatusCode.OK);
        (await check.ReadAsync<ImportResultDto>()).Should().BeEquivalentTo(new { DryRun = true, DeckId = deck.Id, Cards = 1, Duplicates = 1, Invalid = 1 });
        (await student.GetAsync<DeckDto>($"/api/decks/{deck.Id}"))!.CardCount.Should().Be(1);

        (await ImportAsync(student, file, deckId: deck.Id)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.GetAsync<DeckDto>($"/api/decks/{deck.Id}"))!.CardCount.Should().Be(2);
        (await FileErrorAsync(await ImportAsync(student, file, deckId: deck.Id))).Should().NotBeEmpty();
        (await student.GetAsync<List<DeckDto>>("/api/decks")).Should().ContainSingle("no deck is created when cards go into an existing one");
    }

    [Fact]
    public async Task RefusedFiles_CreateNoDeck()
    {
        var student = await StudentClient.RegisterAsync(factory);

        (await FileErrorAsync(await ImportAsync(student, Csv("Q,")))).Should().Contain("None");
        (await FileErrorAsync(await ImportAsync(student, "{]"u8.ToArray(), "a.json"))).Should().Contain("JSON");
        (await FileErrorAsync(await ImportAsync(student, [0xD0, 0x28, 0xFF], "a.json"))).Should().Contain("UTF-8");
        (await FileErrorAsync(await ImportAsync(student, [1, 2, 0, 3]))).Should().Contain("readable text");
        (await FileErrorAsync(await ImportAsync(student, Csv("Q,A"), "a.apkg"))).Should().Contain(".json or .csv");
        (await FileErrorAsync(await ImportAsync(student, []))).Should().NotBeEmpty();
        (await student.Http.PostAsync("/api/decks/import", new MultipartFormDataContent { { new StringContent("x"), "title" } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ImportAsync(student, Csv("Q,A"), title: new string('t', 101))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.GetAsync<List<DeckDto>>("/api/decks")).Should().BeEmpty();
    }

    [Fact]
    public async Task TooLargeFiles_AreRefused()
    {
        var student = await StudentClient.RegisterAsync(factory);

        var slightly = await ImportAsync(student, new byte[ImportExportService.MaxFileBytes + 1]);
        var hugely = await ImportAsync(student, new byte[ImportExportService.MaxFileBytes + 1024 * 1024]);

        (await FileErrorAsync(slightly)).Should().Be(ImportExportService.TooLargeMessage);
        hugely.StatusCode.Should().BeOneOf(HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.BadRequest);
        (await hugely.Content.ReadAsStringAsync()).Should().Contain("5 MB");
    }

    [Fact]
    public async Task ManyCards_AreImportedTogether()
    {
        var student = await StudentClient.RegisterAsync(factory);

        var import = await ImportAsync(student, Csv([.. Enumerable.Range(1, DeckFile.MaxRecords).Select(i => $"Питання {i},Відповідь {i}")]));

        (await import.ReadAsync<ImportResultDto>())!.Cards.Should().Be(2000);
        (await FileErrorAsync(await ImportAsync(student, Csv([.. Enumerable.Range(1, DeckFile.MaxRecords + 1).Select(i => $"Q{i},A")])))).Should().Contain("2000");
    }

    [Fact]
    public async Task NobodyElse_CanExportOrImportIntoADeck()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync();
        await owner.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var member = await StudentClient.RegisterAsync(factory);
        var group = await owner.CreateGroupAsync("Group", member);
        await owner.ShareAsync(group.Id, deck.Id);

        foreach (var other in new[] { member, await StudentClient.RegisterAsync(factory), await StudentClient.AdminAsync(factory) })
        {
            foreach (var format in new[] { "json", "csv" })
            {
                (await other.Http.GetAsync($"/api/decks/{deck.Id}/export?format={format}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            }

            (await ImportAsync(other, Csv("X,Y"), deckId: deck.Id)).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await ImportAsync(other, Csv("X,Y"), deckId: deck.Id, dryRun: true)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var anonymous = factory.CreateClient();
        (await anonymous.GetAsync($"/api/decks/{deck.Id}/export")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync("/api/decks/import", new MultipartFormDataContent { { new ByteArrayContent(Csv("X,Y")), "file", "a.csv" } })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await owner.GetAsync<DeckDto>($"/api/decks/{deck.Id}"))!.CardCount.Should().Be(1);
    }

    [Fact]
    public async Task ACopyOfASharedDeck_BelongsToTheMember_AndCanBeExported()
    {
        var owner = await StudentClient.RegisterAsync(factory, "OWNERNAME");
        var deck = await owner.CreateDeckAsync();
        await owner.CreateCardAsync(deck.Id, new BasicCardContent("Q", "A"));
        var member = await StudentClient.RegisterAsync(factory);
        var group = await owner.CreateGroupAsync("Group", member);
        await owner.ShareAsync(group.Id, deck.Id);
        var copy = await member.CopyOkAsync(deck.Id);

        (await member.Http.GetStringAsync($"/api/decks/{copy.Id}/export")).Should().Contain("\"Q\"").And.NotContain("OWNERNAME").And.NotContain(deck.Id.ToString());
    }

    [Fact]
    public async Task AnArchivedDeck_TakesNoCards()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        await student.PostAsync($"/api/decks/{deck.Id}/archive");

        (await ImportAsync(student, Csv("Q,A"), deckId: deck.Id)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.Http.GetAsync($"/api/decks/{deck.Id}/export")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.Http.GetAsync($"/api/decks/{deck.Id}/export?format=pdf")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
