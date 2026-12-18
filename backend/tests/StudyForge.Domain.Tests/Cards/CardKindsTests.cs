using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Cards;

public sealed class CardKindsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid DeckId = Guid.NewGuid();

    [Fact]
    public void BasicCard_TrimsContent_AndShowsQuestionAndAnswer()
    {
        var card = BasicCard.Create(DeckId, CardOrigin.Manual, "  What is SM-2? ", " A scheduler ", "  ", Now);

        card.Kind.Should().Be(CardKind.Basic);
        card.Front.Should().Be("What is SM-2?");
        card.Back.Should().Be("A scheduler");
        card.Explanation.Should().BeNull();
        card.DeckId.Should().Be(DeckId);
        card.Origin.Should().Be(CardOrigin.Manual);
    }

    [Theory]
    [InlineData("", "A", "question")]
    [InlineData("Q", "   ", "answer")]
    public void BasicCard_RequiresQuestionAndAnswer(string question, string answer, string field)
    {
        var act = () => BasicCard.Create(DeckId, CardOrigin.Manual, question, answer, null, Now);

        act.Should().Throw<DomainValidationException>().Where(e => e.Field == field);
    }

    [Fact]
    public void BasicCard_RejectsTooLongValues()
    {
        var act = () => BasicCard.Create(DeckId, CardOrigin.Manual, new string('q', BasicCard.QuestionMaxLength + 1), "A", null, Now);
        act.Should().Throw<DomainValidationException>().WithMessage("*at most 1000*");

        var explanation = () => BasicCard.Create(DeckId, CardOrigin.Manual, "Q", "A", new string('e', Card.ExplanationMaxLength + 1), Now);
        explanation.Should().Throw<DomainValidationException>().Where(e => e.Field == "explanation");
    }

    [Fact]
    public void Card_RequiresDeck()
    {
        var act = () => BasicCard.Create(Guid.Empty, CardOrigin.Manual, "Q", "A", null, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ClozeCard_RendersFrontAndBackFromGaps()
    {
        var card = ClozeCard.Create(DeckId, CardOrigin.Manual, "SM-2 starts with an ease factor of {{c1::2.5}}.", null, Now);

        card.Kind.Should().Be(CardKind.Cloze);
        card.Front.Should().Be("SM-2 starts with an ease factor of [...].");
        card.Back.Should().Be("SM-2 starts with an ease factor of 2.5.");
        card.Gaps.Should().ContainSingle();
    }

    [Fact]
    public void ClozeCard_Edit_ValidatesBeforeChangingAnything()
    {
        var card = ClozeCard.Create(DeckId, CardOrigin.Manual, "{{c1::a}}", "old", Now);

        card.Invoking(c => c.Edit("no gaps", "new", Now.AddMinutes(1))).Should().Throw<DomainValidationException>()
            .Where(e => e.Field == "text");

        card.Text.Should().Be("{{c1::a}}");
        card.Explanation.Should().Be("old");
        card.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public void MultipleChoiceCard_ShowsCorrectOptionOnBack()
    {
        var card = MultipleChoiceCard.Create(DeckId, CardOrigin.Manual, "2 + 2?", [" 3", "4 ", "5"], 1, null, Now);

        card.Kind.Should().Be(CardKind.MultipleChoice);
        card.Options.Should().Equal("3", "4", "5");
        card.Front.Should().Be("2 + 2?");
        card.Back.Should().Be("4");
        card.CorrectOption.Should().Be("4");
    }

    [Theory]
    [InlineData(new[] { "only" }, 0, "options")]
    [InlineData(new[] { "a", "b", "c", "d", "e", "f", "g" }, 0, "options")]
    [InlineData(new[] { "Same", "same" }, 0, "options")]
    [InlineData(new[] { "a", " " }, 0, "options")]
    [InlineData(new[] { "a", "b" }, 2, "correctIndex")]
    [InlineData(new[] { "a", "b" }, -1, "correctIndex")]
    public void MultipleChoiceCard_ValidatesOptionsAndCorrectIndex(string[] options, int correctIndex, string field)
    {
        var act = () => MultipleChoiceCard.Create(DeckId, CardOrigin.Manual, "Q?", options, correctIndex, null, Now);

        act.Should().Throw<DomainValidationException>().Where(e => e.Field == field);
    }

    [Fact]
    public void MultipleChoiceCard_Edit_ReplacesOptions()
    {
        var card = MultipleChoiceCard.Create(DeckId, CardOrigin.Manual, "Q?", ["a", "b"], 0, null, Now);

        card.Edit("Q2?", ["x", "y", "z"], 2, "z it is", Now.AddDays(1));

        card.Options.Should().Equal("x", "y", "z");
        card.Back.Should().Be("z");
        card.UpdatedAt.Should().Be(Now.AddDays(1));
    }

    [Fact]
    public void Cards_AreComparedByIdentity()
    {
        var a = BasicCard.Create(DeckId, CardOrigin.Manual, "Q", "A", null, Now);
        var b = BasicCard.Create(DeckId, CardOrigin.Manual, "Q", "A", null, Now);

        a.Should().NotBe(b);
        a.Equals(a).Should().BeTrue();
        a.GetHashCode().Should().Be(a.GetHashCode());
    }
}
