using StudyForge.Domain.Cards;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Domain.Tests.Quizzes;

public sealed class QuizBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    private static QuizCandidate Candidate(CardOrigin origin = CardOrigin.Manual, params ReviewGrade[] reviews)
    {
        var card = BasicCard.Create(Guid.NewGuid(), origin, "Q", "A", null, Now);
        if (reviews.Length == 0)
        {
            return new QuizCandidate(card, null);
        }

        var state = ReviewState.StartFor(card.Id, Now);
        foreach (var grade in reviews)
        {
            state.Apply(new Sm2Scheduler(), grade, Now, StudyCalendar.Utc);
        }

        return new QuizCandidate(card, state);
    }

    [Fact]
    public void Build_TakesTheRequestedNumber_WithoutRepeats()
    {
        var candidates = Enumerable.Range(0, 20).Select(_ => Candidate()).ToList();

        var questions = new QuizBuilder(new Random(1)).Build(candidates, 8);

        questions.Should().HaveCount(8);
        questions.Select(q => q.CardId).Should().OnlyHaveUniqueItems().And.BeSubsetOf(candidates.Select(c => (Guid?)c.Card.Id));
    }

    [Fact]
    public void Build_UsesAllCards_WhenThereAreTooFew() =>
        new QuizBuilder(new Random(1)).Build([Candidate(), Candidate()], 10).Should().HaveCount(2);

    [Fact]
    public void Build_LeavesOutCardsThatAreNotReviewable()
    {
        var draft = Candidate(CardOrigin.Ai);
        var rejected = Candidate(CardOrigin.Ai);
        rejected.Card.Reject(Now);
        var suspended = Candidate();
        suspended.Card.Suspend(Now);

        new QuizBuilder(new Random(1)).Build([draft, rejected, suspended], 10).Should().BeEmpty();
    }

    [Fact]
    public void Build_IsRandom_ButReproducibleWithASeed()
    {
        var candidates = Enumerable.Range(0, 20).Select(_ => Candidate()).ToList();
        List<Guid?> Pick(int seed) => [.. new QuizBuilder(new Random(seed)).Build(candidates, 10).Select(q => q.CardId)];

        Pick(1).Should().Equal(Pick(1));
        Pick(1).Should().NotEqual(Pick(2));
    }

    [Fact]
    public void Weight_GrowsWithDifficulty()
    {
        Candidate().Weight.Should().Be(1);
        Candidate(reviews: [ReviewGrade.Easy, ReviewGrade.Easy]).Weight.Should().Be(1);
        var recovered = Candidate(reviews: [ReviewGrade.Again, ReviewGrade.Good]).Weight;
        var justForgotten = Candidate(reviews: [ReviewGrade.Good, ReviewGrade.Again]).Weight;
        var worst = Candidate(reviews: [.. Enumerable.Repeat(ReviewGrade.Again, 10)]).Weight;

        recovered.Should().BeGreaterThan(1.5);
        justForgotten.Should().BeApproximately(recovered + 1, 1e-9);
        worst.Should().BeApproximately(6, 1e-9);
    }

    [Fact]
    public void Build_PrefersHardCards_ButNotAlways()
    {
        var hard = Candidate(reviews: [.. Enumerable.Repeat(ReviewGrade.Again, 10)]);
        var easy = Candidate();
        var builder = new QuizBuilder(new Random(42));

        var hardPicked = Enumerable.Range(0, 1000).Count(_ => builder.Build([easy, hard], 1)[0].CardId == hard.Card.Id);

        hardPicked.Should().BeInRange(800, 910, "weights 6 : 1 mean about 857 of 1000");
    }
}
