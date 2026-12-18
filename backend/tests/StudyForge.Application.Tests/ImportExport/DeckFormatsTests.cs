using System.Text;
using StudyForge.Application.Cards;
using StudyForge.Application.ImportExport;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Tests.ImportExport;

public sealed class DeckFormatsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Deck Deck = Deck.Create(Guid.NewGuid(), "Біологія «клітина»", "Природничі науки", ["іспит", "cells"], Now);

    public static TheoryData<DeckFileFormat> Formats => [DeckFileFormat.Json, DeckFileFormat.Csv];

    private static IDeckExporter Exporter(DeckFileFormat format) => format == DeckFileFormat.Json ? new JsonDeckExporter() : new CsvDeckExporter();

    private static IDeckImporter Importer(DeckFileFormat format) => format == DeckFileFormat.Json ? new JsonDeckImporter() : new CsvDeckImporter();

    private static DeckFile Csv(string text) => new CsvDeckImporter().Read(Encoding.UTF8.GetBytes(text));

    private static DeckFile Json(string text) => new JsonDeckImporter().Read(Encoding.UTF8.GetBytes(text));

    private static string CardsJson(string cards) =>
        $$"""{"format":"studyforge-deck","version":1,"deck":{"title":"T"},"cards":[{{cards}}]}""";

    private static Card Make(CardRecord record) => record.CreateCard(Deck.Id, Now);

    private static string? ProblemOf(CardRecord record)
    {
        try
        {
            Make(record);
            return null;
        }
        catch (DomainValidationException e)
        {
            return e.Message;
        }
    }

    private static Card Generated(Card card, GenerationProvider provider, string? model, bool accept)
    {
        card.SetSource(provider, model, Guid.NewGuid());
        if (accept)
        {
            card.Accept(Now);
        }

        return card;
    }

    private static List<Card> AllKinds()
    {
        var suspended = BasicCard.Create(Deck.Id, CardOrigin.Manual, "Suspended?", "Yes", null, Now);
        suspended.Suspend(Now);
        var learned = BasicCard.Create(Deck.Id, CardOrigin.Manual, "Learned?", "Yes", null, Now);
        learned.RecordReview(30, lapsed: false, Now);
        return
        [
            BasicCard.Create(Deck.Id, CardOrigin.Manual, "Що таке \"осмос\", коротко?", "Рух води;\nкрізь мембрану, ʼїґєі’", "Пояснення: 100 % → так", Now),
            ClozeCard.Create(Deck.Id, CardOrigin.Manual, "The {{c1::mitochondrion::organelle}} makes {{c2::ATP}}.", null, Now),
            Generated(MultipleChoiceCard.Create(Deck.Id, CardOrigin.Ai, "Столиця?", ["Львів", "Київ", "Одеса"], 1, "Так", Now), GenerationProvider.Ollama, "qwen3:8b", true),
            Generated(BasicCard.Create(Deck.Id, CardOrigin.Rule, "What is mitosis?", "Division", null, Now), GenerationProvider.RuleBased, null, true),
            Generated(BasicCard.Create(Deck.Id, CardOrigin.Ai, "Draft?", "Yes", null, Now), GenerationProvider.Ollama, "qwen3:4b", false),
            suspended,
            learned,
        ];
    }

    [Theory]
    [MemberData(nameof(Formats))]
    public void ARoundTrip_KeepsContentStateAndProvenanceOfEveryKind(DeckFileFormat format)
    {
        var cards = AllKinds();

        var file = Importer(format).Read(Exporter(format).Export(Deck, cards, Now));
        var back = file.Records.Select(Make).ToList();

        back.Select(CardContent.From).Should().BeEquivalentTo(cards.Select(CardContent.From), o => o.WithStrictOrdering().RespectingRuntimeTypes());
        back.Should().OnlyContain(c => c.IsImported, "anybody can write \"made by AI\" into a file");
        back.Select(c => (c.Explanation, c.Origin, c.Provider, c.Model)).Should().Equal(cards.Select(c => (c.Explanation, c.Origin, c.Provider, c.Model)));
        back.Select(c => c.Status).Should().Equal(
            CardStatus.New, CardStatus.New, CardStatus.New, CardStatus.New, CardStatus.Draft, CardStatus.Suspended, CardStatus.New);
        back.Should().OnlyContain(c => c.ChunkId == null);
    }

    [Fact]
    public void Json_KeepsDeckDetailsAndIsReadable()
    {
        var bytes = new JsonDeckExporter().Export(Deck, AllKinds(), Now);

        new JsonDeckImporter().Read(bytes).Should().BeEquivalentTo(new { Title = "Біологія «клітина»", Subject = "Природничі науки", Tags = new[] { "іспит", "cells" } });
        Encoding.UTF8.GetString(bytes).Should().Contain("Столиця", "Ukrainian letters are not turned into escape sequences")
            .And.NotContain(Deck.Id.ToString()).And.NotContain(Deck.OwnerId.ToString());
    }

    [Fact]
    public void Csv_StartsWithTheMarkExcelNeeds() =>
        new CsvDeckExporter().Export(Deck, AllKinds(), Now).Should().StartWith(new byte[] { 0xEF, 0xBB, 0xBF });

    public static TheoryData<string> FormulaTexts =>
    [
        "=HYPERLINK(\"http://evil\",\"x\")", "+1", "-1", "@SUM(A1)", "'=already", "''-two", "\"=quoted", "x;=cmd|'/c calc'!A0", "x; =1", "x;\"=1", "a\tb\t=1",
        "- one\n- two\n'- three", "line\r\n=1+1", "＝1", "plain; text, with - and = inside", "'quoted'", "a ; ' =b",
    ];

    [Theory]
    [MemberData(nameof(FormulaTexts))]
    public void Csv_CannotRunFormulas_AndComesBackUnchanged(string text)
    {
        var card = BasicCard.Create(Deck.Id, CardOrigin.Manual, text, text, text, Now);

        var bytes = new CsvDeckExporter().Export(Deck, [card], Now);

        var csv = Encoding.UTF8.GetString(bytes[3..]);
        // However a spreadsheet cuts the file, no piece may begin with a formula sign.
        foreach (var separators in new[] { new[] { ',', '\n', '\r' }, [';', '\n', '\r'], ['\t', '\n', '\r'] })
        {
            csv.Split(separators).Select(p => p.TrimStart(' ', '"')).Should().NotContain(p => p.Length > 0 && "=+-@＝".Contains(p[0]));
        }

        CardContent.From(Make(new CsvDeckImporter().Read(bytes).Records.Single())).Should().Be(new BasicCardContent(card.Question, card.Answer));
    }

    [Fact]
    public void Csv_FromElsewhere_KeepsItsApostrophes() =>
        Make(Csv("question,answer\n'-ing' form,'=x'").Records[0]).Front.Should().Be("'-ing' form");

    [Theory]
    [InlineData("question,answer\nQ,A")]
    [InlineData("question;answer\r\nQ;A\r\n")]
    [InlineData("question\tanswer\rQ\tA")]
    [InlineData("\uFEFFQuestion , ANSWER\n\n\"Q\",\"A\"\n,\n")]
    [InlineData("note,answer,question\nignored,A,Q")]
    public void Csv_AcceptsWhatSpreadsheetsSave(string text) =>
        Csv(text).Records.Select(Make).Should().ContainSingle().Which.Should().BeOfType<BasicCard>().Which.Should().BeEquivalentTo(new { Question = "Q", Answer = "A" });

    [Fact]
    public void Csv_ReadsWindows1251AndUtf16()
    {
        const string text = "question;answer\r\nЩо таке осмос?;Дифузія води крізь їхню мембрану";
        var cp1251 = CodePagesEncodingProvider.Instance.GetEncoding(1251)!.GetBytes(text);
        byte[] utf16 = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(text.Replace(';', '\t'))];

        foreach (var bytes in new[] { cp1251, utf16 })
        {
            Make(new CsvDeckImporter().Read(bytes).Records.Single()).Back.Should().Be("Дифузія води крізь їхню мембрану");
        }
    }

    [Fact]
    public void Csv_ReadsHandWrittenKinds()
    {
        var file = Csv(""""
            kind,question,answer,option1,option2,option3,correct
            cloze,Water is {{c1::H2O}}.,,,,,
            multiple choice,Pick,,A,,C,3
            Basic,"Multi
            line, with ""quotes""",A,,,,
            """");

        var cards = file.Records.Select(Make).ToList();
        cards[0].Should().BeOfType<ClozeCard>();
        cards[1].Should().BeOfType<MultipleChoiceCard>().Which.CorrectOption.Should().Be("C");
        cards[2].Front.ReplaceLineEndings("\n").Should().Be("Multi\nline, with \"quotes\"");
    }

    [Theory]
    [InlineData("kind,question,answer\npoem,Q,A", "Unknown card kind")]
    [InlineData("question,answer\nQ,", "required")]
    [InlineData("question,answer\n,A", "required")]
    [InlineData("question\nQ", "required")]
    [InlineData("question,answer\nQ,A,extra", "more values")]
    [InlineData("kind,question\nCloze,No gap", "gap")]
    [InlineData("kind,question,option1,option2,correct\nMultipleChoice,Q,A,B,3", "correct")]
    [InlineData("kind,question,option1,option2,correct\nMultipleChoice,Q,A,B,", "correct")]
    [InlineData("kind,question,option1,option2,correct\nMultipleChoice,Q,A,a,1", "different")]
    [InlineData("question,answer,status\nQ,A,Mastered", "one of")]
    [InlineData("question,answer,status\nQ,A,1", "one of")]
    [InlineData("question,answer,status\nQ,A,Rejected", "Rejected")]
    [InlineData("question,answer,origin\nQ,A,Robot", "one of")]
    [InlineData("question,answer,origin,provider\nQ,A,Ai,RuleBased", "cannot come from")]
    public void Csv_ReportsWrongRows(string text, string problem) =>
        ProblemOf(Csv(text).Records.Single()).Should().Contain(problem);

    [Fact]
    public void Csv_CountsRowsLikeASpreadsheet() =>
        Csv("question,answer\n\n\"two\nlines\",A\n\nQ,A").Records.Select(r => r.Position).Should().Equal("Row 3", "Row 5");

    [Theory]
    [InlineData("", "question")]
    [InlineData("front,back\nQ,A", "question")]
    [InlineData("question,answer,Question\nQ,A,B", "same name")]
    [InlineData("question,answer\n\"Q,A", "never closed")]
    public void Csv_RefusesUnreadableFiles(string text, string message) =>
        FluentActions.Invoking(() => Csv(text)).Should().Throw<DeckFileException>().WithMessage($"*{message}*");

    [Fact]
    public void Csv_RefusesBinaryFiles() =>
        FluentActions.Invoking(() => new CsvDeckImporter().Read([0x50, 0x4B, 3, 4, 0, 0, 0, 1])).Should().Throw<DeckFileException>().WithMessage("*readable text*");

    [Fact]
    public void TooManyCards_AreRefused_AndTheLimitItselfIsNot()
    {
        static string Rows(int count) => "question,answer\n" + string.Concat(Enumerable.Range(0, count).Select(i => $"Q{i},A\n"));
        static string Cards(int count) => CardsJson(string.Join(',', Enumerable.Range(0, count).Select(i => $$"""{"kind":"Basic","question":"Q{{i}}","answer":"A"}""")));

        Csv(Rows(DeckFile.MaxRecords)).Records.Should().HaveCount(2000);
        Json(Cards(DeckFile.MaxRecords)).Records.Should().HaveCount(2000);
        FluentActions.Invoking(() => Csv(Rows(DeckFile.MaxRecords + 1))).Should().Throw<DeckFileException>().WithMessage("*2000*");
        FluentActions.Invoking(() => Json(Cards(DeckFile.MaxRecords + 1))).Should().Throw<DeckFileException>().WithMessage("*2000*");
    }

    [Fact]
    public void HostileCsv_IsReadInReasonableTime()
    {
        var apostrophes = "question,answer\n" + new string('\'', 2_000_000) + "=,A";
        var blankRows = "question,answer\n" + new string('\n', 4_000_000) + "Q,A";
        var header = string.Join(',', CsvColumnsForTest);
        var ownHeader = header + "\nBasic," + new string('\'', 2_000_000) + "=";

        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var text in new[] { apostrophes, blankRows, ownHeader })
        {
            Csv(text).Records.Should().ContainSingle();
        }

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10));
    }

    private static readonly string[] CsvColumnsForTest =
        ["kind", "question", "answer", "option1", "option2", "option3", "option4", "option5", "option6", "correct", "explanation", "status", "origin", "provider", "model"];

    [Theory]
    [InlineData("not json", "valid JSON")]
    [InlineData("{\"format\":\"studyforge-deck\",\n\"version\":1,", "valid JSON")]
    [InlineData("[]", "not a StudyForge deck")]
    [InlineData("{}", "not a StudyForge deck")]
    [InlineData("{\"format\":7}", "not a StudyForge deck")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":2,\"deck\":{},\"cards\":[]}", "version")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":\"1\",\"deck\":{},\"cards\":[]}", "version")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":1,\"deck\":{},\"cards\":{}}", "no list of cards")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":1,\"cards\":[]}", "no deck")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":1,\"deck\":{\"title\":5},\"cards\":[]}", "title")]
    [InlineData("{\"format\":\"studyforge-deck\",\"version\":1,\"deck\":{\"tags\":\"a\"},\"cards\":[]}", "tags")]
    [InlineData("[[[[[[[[[[[[1]]]]]]]]]]]]", "valid JSON")]
    public void Json_RefusesUnreadableFiles(string text, string message) =>
        FluentActions.Invoking(() => Json(text)).Should().Throw<DeckFileException>().WithMessage($"*{message}*");

    [Fact]
    public void Json_MustBeUtf8() =>
        FluentActions.Invoking(() => new JsonDeckImporter().Read(CodePagesEncodingProvider.Instance.GetEncoding(1251)!.GetBytes(CardsJson("\"Привіт\""))))
            .Should().Throw<DeckFileException>().WithMessage("*UTF-8*");

    [Theory]
    [InlineData("5", "not a card")]
    [InlineData("{}", "kind")]
    [InlineData("{\"kind\":\"Poem\"}", "Unknown card kind")]
    [InlineData("{\"kind\":\"Basic\",\"question\":\"Q\"}", "required")]
    [InlineData("{\"kind\":\"Basic\",\"question\":[\"Q\"],\"answer\":\"A\"}", "must be text")]
    [InlineData("{\"kind\":\"Basic\",\"question\":\"Q\\u0000\",\"answer\":\"A\"}", "control characters")]
    [InlineData("{\"kind\":\"Basic\",\"question\":\"\\ud800\",\"answer\":\"A\"}", "broken characters")]
    [InlineData("{\"kind\":\"MultipleChoice\",\"question\":\"Q\",\"options\":[\"A\",\"B\"]}", "correct")]
    [InlineData("{\"kind\":\"MultipleChoice\",\"question\":\"Q\",\"options\":[\"A\",null],\"correctIndex\":0}", "must be text")]
    [InlineData("{\"kind\":\"MultipleChoice\",\"question\":\"Q\",\"options\":[\"A\",\"B\"],\"correctIndex\":0.5}", "correct")]
    public void Json_ReportsWrongCards(string card, string problem) =>
        ProblemOf(Json(CardsJson(card)).Records.Single()).Should().Contain(problem);

    [Fact]
    public void TooLongTexts_AreReported() =>
        ProblemOf(Csv($"question,answer\n{new string('q', 1001)},A").Records.Single()).Should().Contain("1000");
}
