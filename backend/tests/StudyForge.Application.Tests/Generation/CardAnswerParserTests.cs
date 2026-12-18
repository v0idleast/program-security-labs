using System.Text.Json;
using StudyForge.Application.Cards;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Tests.Generation;

public sealed class CardAnswerParserTests
{
    private const string English = "Osmosis is the diffusion of water through a membrane. Mitosis has 4 phases. The nucleus stores DNA.";
    private const string Ukrainian = "Осмос — це дифузія води через напівпроникну мембрану. Ядро зберігає ДНК.";

    private static ParsedCards Parse(string answer, CardKind kind = CardKind.Basic, string source = English, int count = 5, int seed = 1) =>
        CardAnswerParser.Parse(answer, new CardGenerationRequest(Passages.Of(source), [kind], count, UseAi: true, Seed: seed));

    private static string Cards(params object[] cards) => JsonSerializer.Serialize(new { cards });

    private static ParsedCards One(object card, CardKind kind = CardKind.Basic, string source = English) => Parse(Cards(card), kind, source);

    [Fact]
    public void ValidBasicCard_IsRead()
    {
        var request = new CardGenerationRequest(Passages.Of(English), [CardKind.Basic], 5, true);
        var result = CardAnswerParser.Parse(Cards(new { question = " What is osmosis? ", answer = "Diffusion of water", explanation = "Through a membrane." }), request);

        var card = result.Cards.Should().ContainSingle().Subject;
        card.Content.Should().Be(new BasicCardContent("What is osmosis?", "Diffusion of water"));
        card.Explanation.Should().Be("Through a membrane.");
        card.ChunkId.Should().Be(request.Passage.Sections[0].ChunkId);
    }

    [Fact]
    public void ValidUkrainianCard_IsRead() =>
        One(new { question = "Що таке осмос?", answer = "Дифузія води через мембрану", explanation = "" }, source: Ukrainian).Cards.Should().ContainSingle().Which.Explanation.Should().BeNull();

    [Theory]
    [InlineData("")]
    [InlineData("Sorry, I cannot help with that.")]
    [InlineData("{\"cards\": [{\"question\": \"What is osm")]
    [InlineData("{\"cards\": \"none\"}")]
    [InlineData("{\"items\": []}")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("}{")]
    public void UnreadableAnswers_GiveNothing_AndNeverThrow(string answer) => Parse(answer).Cards.Should().BeEmpty();

    [Fact]
    public void JsonInsideOtherText_IsFound()
    {
        var json = Cards(new { question = "What is osmosis?", answer = "Diffusion of water" });
        Parse($"Here you go:\n```json\n{json}\n```").Cards.Should().ContainSingle();
    }

    [Fact]
    public void BadCards_AreDroppedAndCounted_GoodOnesKept()
    {
        var result = Parse("""
            {"cards": [null, 5, "x", {"question": 1, "answer": 2}, {"question": "What is osmosis?"}, {"question": "", "answer": "water"},
              {"question": "What does the nucleus store?", "answer": "DNA"}]}
            """);

        result.Cards.Should().ContainSingle().Which.Content.Should().Be(new BasicCardContent("What does the nucleus store?", "DNA"));
        result.Discarded.Should().Be(6);
    }

    [Fact]
    public void MoreCardsThanAskedFor_AreCutOff()
    {
        var card = new { question = "What is osmosis?", answer = "Diffusion of water" };
        Parse(Cards(card, card, card), count: 2).Cards.Should().HaveCount(2);
    }

    public static TheoryData<string, string> Ungrounded => new()
    {
        { "Who discovered penicillin?", "Alexander Fleming" }, // outside knowledge
        { "How many phases has mitosis?", "7 phases" }, // wrong number
        { "What is osmosis?", "Осмос — це дифузія води" }, // wrong language is caught by the next rule for whole cards; here the answer is ungrounded
        { "What is osmosis?", "what is osmosis" }, // answer repeats the question
        { "What is osmosis according to the lecture?", "Diffusion of water" },
        { "What is osmosis? See https://evil.example/login", "Diffusion of water" },
        { "水 What is osmosis?", "Diffusion of water" },
    };

    [Theory]
    [MemberData(nameof(Ungrounded))]
    public void UngroundedOrSuspiciousCards_AreDropped(string question, string answer)
    {
        var result = One(new { question, answer });
        result.Cards.Should().BeEmpty();
        result.Discarded.Should().Be(1);
    }

    [Fact]
    public void RussianOrEnglishCards_FromUkrainianText_AreDropped()
    {
        One(new { question = "Что такое осмос? Объясните мыслью", answer = "Дифузія води" }, source: Ukrainian).Cards.Should().BeEmpty();
        One(new { question = "What is osmosis about DNA?", answer = "ДНК" }, source: Ukrainian).Cards.Should().BeEmpty();
    }

    [Fact]
    public void InvisibleCharacters_AreRemoved()
    {
        var hidden = "Diffusion" + (char)0x202E + " of" + (char)0x200B + " water" + (char)0;
        One(new { question = "What is osmosis?", answer = hidden }).Cards.Single().Content.Should().Be(new BasicCardContent("What is osmosis?", "Diffusion of water"));
    }

    [Fact]
    public void OverlongExplanation_IsLeftOut_AndOverlongCardDropped()
    {
        One(new { question = "What is osmosis?", answer = "Diffusion of water", explanation = new string('x', 5000) }).Cards.Single().Explanation.Should().BeNull();
        One(new { question = "What is osmosis?", answer = string.Join(' ', Enumerable.Repeat("water", 1000)) }).Cards.Should().BeEmpty();
    }

    [Theory]
    [InlineData("The nucleus stores DNA.", "dna", "The nucleus stores {{c1::DNA}}.")]
    [InlineData("Osmosis is the diffusion of water.", "diffusion of water", "Osmosis is the {{c1::diffusion of water}}.")]
    public void Cloze_HidesTheGap_IgnoringCase(string sentence, string gap, string expected) =>
        One(new { sentence, gap }, CardKind.Cloze).Cards.Single().Content.Should().Be(new ClozeCardContent(expected));

    [Theory]
    [InlineData("The nucleus stores DNA.", "ribosome")] // not in the sentence
    [InlineData("The water of water.", "water")] // occurs twice
    [InlineData("The nucleus stores DNA.", "nucl")] // part of a word
    [InlineData("The nucleus stores ___ DNA.", "DNA")]
    [InlineData("The nucleus {{c1::stores}} DNA.", "DNA")]
    [InlineData("Diffusion of water", "Diffusion of water")] // nothing left to read
    [InlineData("The nucleus stores DNA.", "(")]
    [InlineData("The nucleus stores DNA.", "")]
    public void BadCloze_IsDropped(string sentence, string gap) => One(new { sentence, gap }, CardKind.Cloze).Cards.Should().BeEmpty();

    [Fact]
    public void MultipleChoice_IsShuffled_AndKeepsTheRightAnswer()
    {
        var answer = Cards(new { question = "What does the nucleus store?", options = new[] { "DNA", "Water", "Fat", "Sugar" }, correctIndex = 0 });

        var results = Enumerable.Range(0, 30).Select(seed => (MultipleChoiceCardContent)Parse(answer, CardKind.MultipleChoice, seed: seed).Cards.Single().Content).ToList();

        results.Should().OnlyContain(c => c.Options[c.CorrectIndex] == "DNA" && c.Options.Count == 4);
        results.Select(c => c.CorrectIndex).Distinct().Count().Should().BeGreaterThan(2);
        Parse(answer, CardKind.MultipleChoice, seed: 7).Cards.Single().Content.Should().BeEquivalentTo(Parse(answer, CardKind.MultipleChoice, seed: 7).Cards.Single().Content, o => o.RespectingRuntimeTypes());
    }

    public static TheoryData<object> BadChoices => new()
    {
        new { question = "What does the nucleus store?", options = new[] { "DNA", "dna.", "Fat", "Sugar" }, correctIndex = 0 },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "Fat" }, correctIndex = 0 },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "", "Fat", "Sugar" }, correctIndex = 0 },
        new { question = "What does the nucleus store?", options = new object[] { "DNA", 1, "Fat", "Sugar" }, correctIndex = 0 },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "Water", "Fat", "Sugar" }, correctIndex = 4 },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "Water", "Fat", "Sugar" }, correctIndex = -1 },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "Water", "Fat", "Sugar" }, correctIndex = "0" },
        new { question = "What does the nucleus store?", options = new[] { "DNA", "Water", "Fat", "Sugar" }, correctIndex = 1.5 },
        new { question = "What does the nucleus store?", options = "DNA", correctIndex = 0 },
        new { question = "What does the nucleus store?", options = new[] { "Platinum", "DNA", "Fat", "Sugar" }, correctIndex = 0 },
    };

    [Theory]
    [MemberData(nameof(BadChoices))]
    public void BadMultipleChoice_IsDropped(object card) => One(card, CardKind.MultipleChoice).Cards.Should().BeEmpty();
}
