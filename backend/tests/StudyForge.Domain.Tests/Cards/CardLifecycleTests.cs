using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Cards;

public sealed class CardLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddMinutes(5);
    private static readonly Guid DeckId = Guid.NewGuid();

    private static BasicCard Draft() => BasicCard.Create(DeckId, CardOrigin.Ai, "Q?", "A", null, Now);

    private static BasicCard Manual() => BasicCard.Create(DeckId, CardOrigin.Manual, "Q?", "A", null, Now);

    [Fact]
    public void ManualCard_StartsAsNew_GeneratedCard_StartsAsDraft()
    {
        Manual().Status.Should().Be(CardStatus.New);
        Draft().Status.Should().Be(CardStatus.Draft);
        BasicCard.Create(DeckId, CardOrigin.Rule, "Q?", "A", null, Now).Status.Should().Be(CardStatus.Draft);
    }

    [Fact]
    public void Accept_MovesDraftToNew_AndTouchesUpdatedAt()
    {
        var card = Draft();

        card.Accept(Later);

        card.Status.Should().Be(CardStatus.New);
        card.IsReviewable.Should().BeTrue();
        card.CreatedAt.Should().Be(Now);
        card.UpdatedAt.Should().Be(Later);
    }

    [Fact]
    public void Reject_MovesDraftToRejected()
    {
        var card = Draft();

        card.Reject(Later);

        card.Status.Should().Be(CardStatus.Rejected);
        card.IsReviewable.Should().BeFalse();
    }

    [Theory]
    [InlineData(CardStatus.New)]
    [InlineData(CardStatus.Learning)]
    [InlineData(CardStatus.Mature)]
    [InlineData(CardStatus.Suspended)]
    [InlineData(CardStatus.Rejected)]
    public void AcceptAndReject_OutsideDraft_Throw(CardStatus status)
    {
        var card = CardIn(status);

        card.Invoking(c => c.Accept(Later)).Should().Throw<InvalidStateTransitionException>()
            .Where(e => e.FromState == status.ToString() && e.Action == "Accept");
        card.Invoking(c => c.Reject(Later)).Should().Throw<InvalidStateTransitionException>();
        card.Status.Should().Be(status);
    }

    [Theory]
    [InlineData(CardStatus.New)]
    [InlineData(CardStatus.Learning)]
    [InlineData(CardStatus.Mature)]
    public void SuspendThenUnsuspend_ReturnsToPreviousState(CardStatus status)
    {
        var card = CardIn(status);

        card.Suspend(Later);
        card.Status.Should().Be(CardStatus.Suspended);
        card.StatusBeforeSuspension.Should().Be(status);
        card.IsReviewable.Should().BeFalse();

        card.Unsuspend(Later);
        card.Status.Should().Be(status);
        card.StatusBeforeSuspension.Should().BeNull();
    }

    [Theory]
    [InlineData(CardStatus.Draft)]
    [InlineData(CardStatus.Suspended)]
    [InlineData(CardStatus.Rejected)]
    public void Suspend_FromDraftSuspendedOrRejected_Throws(CardStatus status)
    {
        CardIn(status).Invoking(c => c.Suspend(Later)).Should().Throw<InvalidStateTransitionException>();
    }

    [Theory]
    [InlineData(CardStatus.Draft)]
    [InlineData(CardStatus.New)]
    [InlineData(CardStatus.Rejected)]
    public void Unsuspend_WhenNotSuspended_Throws(CardStatus status)
    {
        CardIn(status).Invoking(c => c.Unsuspend(Later)).Should().Throw<InvalidStateTransitionException>();
    }

    [Theory]
    [InlineData(1, false, CardStatus.Learning)]
    [InlineData(20, false, CardStatus.Learning)]
    [InlineData(21, false, CardStatus.Mature)]
    [InlineData(40, true, CardStatus.Learning)]
    public void RecordReview_SetsLearningOrMatureByInterval(int interval, bool lapsed, CardStatus expected)
    {
        var card = Manual();

        card.RecordReview(interval, lapsed, Later);

        card.Status.Should().Be(expected);
    }

    [Fact]
    public void RecordReview_OnMatureCardWithLapse_ReturnsToLearning()
    {
        var card = CardIn(CardStatus.Mature);

        card.RecordReview(1, lapsed: true, Later);

        card.Status.Should().Be(CardStatus.Learning);
    }

    [Theory]
    [InlineData(CardStatus.Draft)]
    [InlineData(CardStatus.Suspended)]
    [InlineData(CardStatus.Rejected)]
    public void RecordReview_OnNonReviewableCard_Throws(CardStatus status)
    {
        CardIn(status).Invoking(c => c.RecordReview(1, false, Later)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Edit_KeepsStatus_ButRejectedCardsCannotBeEdited()
    {
        var suspended = CardIn(CardStatus.Suspended);
        suspended.Edit("New question?", "New answer", "Because.", Later);
        suspended.Status.Should().Be(CardStatus.Suspended);
        suspended.Question.Should().Be("New question?");
        suspended.Explanation.Should().Be("Because.");

        var rejected = CardIn(CardStatus.Rejected);
        rejected.Invoking(c => c.Edit("x", "y", null, Later)).Should().Throw<InvalidStateTransitionException>()
            .Where(e => e.Action == "Edit");
    }

    private static BasicCard CardIn(CardStatus status)
    {
        var card = status == CardStatus.Draft || status == CardStatus.Rejected ? Draft() : Manual();
        switch (status)
        {
            case CardStatus.Rejected:
                card.Reject(Now);
                break;
            case CardStatus.Learning:
                card.RecordReview(3, false, Now);
                break;
            case CardStatus.Mature:
                card.RecordReview(30, false, Now);
                break;
            case CardStatus.Suspended:
                card.Suspend(Now);
                break;
        }

        card.Status.Should().Be(status);
        return card;
    }
}
