using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Quizzes;

namespace StudyForge.Domain.Tests.Quizzes;

public sealed class QuizQuestionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid DeckId = Guid.NewGuid();

    private static bool Check(QuizQuestion question, params string[] values)
    {
        question.Answer(values);
        return question.Grade();
    }

    [Fact]
    public void BasicCard_BecomesTypedQuestion()
    {
        var card = BasicCard.Create(DeckId, CardOrigin.Manual, "Powerhouse?", "Mitochondrion", "Makes ATP", Now);

        var question = card.CreateQuizQuestion(new Random(1));

        question.Should().BeOfType<TypedQuestion>();
        question.Should().BeEquivalentTo(new { CardId = (Guid?)card.Id, Kind = CardKind.Basic, Prompt = "Powerhouse?", Explanation = "Makes ATP" });
        question.Options.Should().BeEmpty();
        question.Hints.Should().HaveCount(1);
        Check(question, "mitochondrian").Should().BeTrue();
        Check(question, "nucleus").Should().BeFalse();
    }

    [Fact]
    public void ClozeCard_NeedsEveryGap_InOrder()
    {
        var card = ClozeCard.Create(DeckId, CardOrigin.Manual, "{{c1::Kyiv}} is the capital of {{c2::Ukraine::country}}, since {{c3::1991}}.", null, Now);

        var question = card.CreateQuizQuestion(new Random(1));

        question.Prompt.Should().Be("[...] is the capital of [country], since [...].");
        question.Hints.Should().Equal(null, "country", null);
        question.CorrectAnswers.Should().Equal("Kyiv", "Ukraine", "1991");
        Check(question, "kyiv", "ukraine", "1991").Should().BeTrue();
        Check(question, "Kyiv", "Ukraine", "").Should().BeFalse();
        Check(question, "Ukraine", "Kyiv", "1991").Should().BeFalse();
        Check(question, "Kyiv", "Ukraine", "1990").Should().BeFalse();
    }

    [Fact]
    public void ChoiceCard_IsShuffled_AndKeepsTheRightOption()
    {
        var card = MultipleChoiceCard.Create(DeckId, CardOrigin.Manual, "Pick", ["right", "b", "c", "d"], 0, null, Now);

        var questions = Enumerable.Range(0, 100).Select(seed => (ChoiceQuestion)card.CreateQuizQuestion(new Random(seed))).ToList();

        questions.Should().AllSatisfy(q =>
        {
            q.Options.Should().BeEquivalentTo("right", "b", "c", "d");
            q.CorrectAnswers.Should().Equal("right");
            q.Options[q.CorrectIndex].Should().Be("right");
            Check(q, $"{q.CorrectIndex}").Should().BeTrue();
            Check(q, $"{(q.CorrectIndex + 1) % 4}").Should().BeFalse();
        });
        questions.Select(q => q.CorrectIndex).Distinct().Should().HaveCount(4);
        ((ChoiceQuestion)card.CreateQuizQuestion(new Random(7))).Options.Should().Equal(questions[7].Options, "the same seed gives the same order");
    }

    [Fact]
    public void ChoiceCard_KeepsAllOfTheAboveLast()
    {
        var card = MultipleChoiceCard.Create(DeckId, CardOrigin.Manual, "Pick", ["a", "All of the above", "c"], 1, null, Now);

        for (var seed = 0; seed < 20; seed++)
        {
            var question = (ChoiceQuestion)card.CreateQuizQuestion(new Random(seed));
            question.CorrectIndex.Should().Be(2);
            question.Options[2].Should().Be("All of the above");
        }
    }

    [Fact]
    public void Question_IsACopy_NotAffectedByCardEdits()
    {
        var card = BasicCard.Create(DeckId, CardOrigin.Manual, "Old?", "old answer", "old", Now);
        var question = card.CreateQuizQuestion(new Random(1));

        card.Edit("New?", "new answer", "new", Now);

        question.Prompt.Should().Be("Old?");
        question.Explanation.Should().Be("old");
        Check(question, "old answer").Should().BeTrue();
    }

    [Fact]
    public void Answer_RejectsValuesThatDoNotFit()
    {
        var typed = new TypedQuestion(Guid.NewGuid(), "Q", "A", null);
        var choice = new ChoiceQuestion(Guid.NewGuid(), "Q", ["a", "b"], 0, null, new Random(1));

        FluentActions.Invoking(() => typed.Answer(["a", "b"])).Should().Throw<DomainValidationException>();
        FluentActions.Invoking(() => typed.Answer([new string('x', QuizQuestion.AnswerMaxLength + 1)])).Should().Throw<DomainValidationException>();
        FluentActions.Invoking(() => choice.Answer(["2"])).Should().Throw<DomainValidationException>();
        FluentActions.Invoking(() => choice.Answer(["-1"])).Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void NoAnswer_IsWrong_AndCanBeClearedAgain()
    {
        var question = new TypedQuestion(Guid.NewGuid(), "Q", "A", null);

        question.Grade().Should().BeFalse();
        question.Answer(["A"]);
        question.Answer(["  "]);
        question.GivenAnswers.Should().BeEmpty();
        question.Grade().Should().BeFalse();
    }
}
