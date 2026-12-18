using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Cards;

public sealed class CardCopyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Target = Guid.NewGuid();

    public static TheoryData<Card> AllKinds => new(
        BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", "A", "why", Now),
        ClozeCard.Create(Guid.NewGuid(), CardOrigin.Manual, "{{c1::Kyiv}} is the capital.", null, Now),
        MultipleChoiceCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", ["x", "y", "z"], 2, "why", Now));

    [Theory]
    [MemberData(nameof(AllKinds))]
    public void Copy_HasTheSameContentInAnotherDeck(Card card)
    {
        var copy = card.CopyTo(Target, Now.AddDays(1));

        copy.Should().BeOfType(card.GetType());
        copy.Id.Should().NotBe(card.Id);
        copy.DeckId.Should().Be(Target);
        copy.CreatedAt.Should().Be(Now.AddDays(1));
        (copy.Front, copy.Back, copy.Explanation, copy.Status).Should().Be((card.Front, card.Back, card.Explanation, CardStatus.New));
    }

    [Fact]
    public void Copy_OfMultipleChoice_KeepsOptionsAndAnswer()
    {
        var card = MultipleChoiceCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", ["x", "y", "z"], 2, null, Now);

        var copy = (MultipleChoiceCard)card.CopyTo(Target, Now);

        copy.Options.Should().Equal("x", "y", "z");
        copy.CorrectIndex.Should().Be(2);
    }

    [Theory]
    [InlineData(GenerationProvider.Ollama, "qwen3:8b", CardOrigin.Ai)]
    [InlineData(GenerationProvider.RuleBased, null, CardOrigin.Rule)]
    public void Copy_KeepsAuthorship_ButNotTheLectureText(GenerationProvider provider, string? model, CardOrigin origin)
    {
        var card = BasicCard.Create(Guid.NewGuid(), origin, "Q", "A", null, Now);
        card.SetSource(provider, model, Guid.NewGuid());
        card.Accept(Now);

        var copy = card.CopyTo(Target, Now);

        (copy.Origin, copy.Provider, copy.Model).Should().Be((origin, provider, model));
        copy.Status.Should().Be(CardStatus.New);
        copy.ChunkId.Should().BeNull();
    }

    [Fact]
    public void Copy_DoesNotTakeOverLearningProgress()
    {
        var mature = BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", "A", null, Now);
        mature.RecordReview(30, lapsed: false, Now);
        var suspended = BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", "A", null, Now);
        suspended.Suspend(Now);

        mature.CopyTo(Target, Now).Status.Should().Be(CardStatus.New);
        var copy = suspended.CopyTo(Target, Now);
        copy.Status.Should().Be(CardStatus.New);
        copy.StatusBeforeSuspension.Should().BeNull();
        (mature.Status, suspended.Status).Should().Be((CardStatus.Mature, CardStatus.Suspended));
    }

    [Fact]
    public void DraftsAndRejectedCards_CannotBeCopied()
    {
        var draft = BasicCard.Create(Guid.NewGuid(), CardOrigin.Ai, "Q", "A", null, Now);
        var rejected = BasicCard.Create(Guid.NewGuid(), CardOrigin.Ai, "Q", "A", null, Now);
        rejected.Reject(Now);

        draft.IsAccepted.Should().BeFalse();
        rejected.IsAccepted.Should().BeFalse();
        FluentActions.Invoking(() => draft.CopyTo(Target, Now)).Should().Throw<InvalidStateTransitionException>();
        FluentActions.Invoking(() => rejected.CopyTo(Target, Now)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void DeckCopy_BelongsToTheNewOwnerAndRemembersItsSource()
    {
        var deck = Deck.Create(Guid.NewGuid(), "Cells", "BIO", ["exam"], Now);
        var student = Guid.NewGuid();

        var copy = deck.CopyFor(student, Now.AddDays(1));

        copy.IsOwnedBy(student).Should().BeTrue();
        (copy.Title, copy.Subject, copy.IsCopy, copy.SourceDeckId, copy.IsArchived).Should().Be(("Cells", "BIO", true, deck.Id, false));
        copy.Tags.Should().Equal("exam");
        (deck.IsCopy, deck.SourceDeckId).Should().Be((false, null));
    }

    [Fact]
    public void ACopyOfAnImportedCard_IsStillMarkedAsImported()
    {
        var own = BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", "A", null, Now);
        var imported = BasicCard.Create(Guid.NewGuid(), CardOrigin.Manual, "Q", "A", null, Now);
        imported.MarkImported();

        own.CopyTo(Target, Now).IsImported.Should().BeFalse();
        imported.CopyTo(Target, Now).IsImported.Should().BeTrue("copying must not make an unverified claim look verified");
    }
}
