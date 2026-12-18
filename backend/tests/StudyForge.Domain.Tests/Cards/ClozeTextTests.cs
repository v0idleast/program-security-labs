using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Cards;

public sealed class ClozeTextTests
{
    [Fact]
    public void Parse_ReadsGapsWithNumbersAnswersAndHints()
    {
        var cloze = ClozeText.Parse("{{c1::Kyiv}} is the capital of {{c2::Ukraine::country}}.");

        cloze.Gaps.Should().Equal(new ClozeGap(1, "Kyiv", null), new ClozeGap(2, "Ukraine", "country"));
    }

    [Fact]
    public void RenderPrompt_HidesAnswers_AndShowsHints()
    {
        var cloze = ClozeText.Parse("{{c1::Kyiv}} is the capital of {{c2::Ukraine::country}}.");

        cloze.RenderPrompt().Should().Be("[...] is the capital of [country].");
        cloze.RenderAnswer().Should().Be("Kyiv is the capital of Ukraine.");
    }

    [Fact]
    public void Parse_AllowsRepeatedNumbersAndNonLatinText()
    {
        var cloze = ClozeText.Parse("Фотосинтез відбувається у {{c1::хлоропластах}}; {{c1::хлорофіл}} поглинає світло.");

        cloze.Gaps.Should().HaveCount(2).And.OnlyContain(g => g.Number == 1);
        cloze.RenderAnswer().Should().Be("Фотосинтез відбувається у хлоропластах; хлорофіл поглинає світло.");
    }

    [Fact]
    public void Parse_TrimsAnswerAndTreatsBlankHintAsNone()
    {
        ClozeText.Parse("x {{c3:: H2O ::  }}").Gaps.Single().Should().Be(new ClozeGap(3, "H2O", null));
    }

    [Theory]
    [InlineData("No gaps here.", "at least one gap")]
    [InlineData("Empty {{c1::}} gap", "needs an answer")]
    [InlineData("Blank {{c1::   }} gap", "needs an answer")]
    [InlineData("Unclosed {{c1::Paris", "not closed")]
    [InlineData("Stray }} braces {{c1::ok}}", "not closed")]
    [InlineData("Wrong {{x1::Paris}} prefix", "not closed")]
    [InlineData("Zero {{c0::Paris}}", "start at c1")]
    [InlineData("Nested {{c1::a {{c2::b}} c}}", "not closed")]
    public void Parse_RejectsMalformedText(string text, string messagePart)
    {
        var act = () => ClozeText.Parse(text, "clozeText");

        act.Should().Throw<DomainValidationException>()
            .Where(e => e.Field == "clozeText")
            .WithMessage($"*{messagePart}*");
    }
}
