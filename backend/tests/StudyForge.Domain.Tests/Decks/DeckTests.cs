using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Decks;

public sealed class DeckTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid OwnerId = Guid.NewGuid();

    [Fact]
    public void Create_TrimsValues_AndNormalisesTags()
    {
        var deck = Deck.Create(OwnerId, "  Biology  ", "  ", ["Cells", " cells ", "", "EXAM"], Now);

        deck.Id.Should().NotBeEmpty();
        deck.Title.Should().Be("Biology");
        deck.Subject.Should().BeNull();
        deck.Tags.Should().Equal("cells", "exam");
        deck.IsArchived.Should().BeFalse();
        deck.IsOwnedBy(OwnerId).Should().BeTrue();
        deck.IsOwnedBy(Guid.NewGuid()).Should().BeFalse();
        deck.CreatedAt.Should().Be(Now);
        deck.UpdatedAt.Should().Be(Now);
    }

    [Fact]
    public void Create_RequiresOwnerAndTitle()
    {
        FluentActions.Invoking(() => Deck.Create(Guid.Empty, "T", null, null, Now)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Deck.Create(OwnerId, "   ", null, null, Now)).Should().Throw<DomainValidationException>()
            .Where(e => e.Field == "title");
    }

    [Fact]
    public void Create_LimitsLengthsAndTagCount()
    {
        FluentActions.Invoking(() => Deck.Create(OwnerId, new string('t', 101), null, null, Now))
            .Should().Throw<DomainValidationException>().Where(e => e.Field == "title");
        FluentActions.Invoking(() => Deck.Create(OwnerId, "T", new string('s', 101), null, Now))
            .Should().Throw<DomainValidationException>().Where(e => e.Field == "subject");
        FluentActions.Invoking(() => Deck.Create(OwnerId, "T", null, [new string('x', 31)], Now))
            .Should().Throw<DomainValidationException>().Where(e => e.Field == "tags");
        FluentActions.Invoking(() => Deck.Create(OwnerId, "T", null, Enumerable.Range(1, 11).Select(i => $"t{i}"), Now))
            .Should().Throw<DomainValidationException>().WithMessage("*at most 10 tags*");
    }

    [Fact]
    public void UpdateDetails_ChangesValuesAndTimestamp()
    {
        var deck = Deck.Create(OwnerId, "Old", null, null, Now);

        deck.UpdateDetails("New", "Chemistry", ["lab"], Now.AddHours(1));

        deck.Title.Should().Be("New");
        deck.Subject.Should().Be("Chemistry");
        deck.Tags.Should().Equal("lab");
        deck.UpdatedAt.Should().Be(Now.AddHours(1));
    }

    [Fact]
    public void ArchiveAndUnarchive_FollowTheStateMachine()
    {
        var deck = Deck.Create(OwnerId, "Deck", null, null, Now);

        deck.Archive(Now);
        deck.IsArchived.Should().BeTrue();
        deck.Invoking(d => d.Archive(Now)).Should().Throw<InvalidStateTransitionException>();
        deck.Invoking(d => d.UpdateDetails("x", null, null, Now)).Should().Throw<InvalidStateTransitionException>();
        deck.Invoking(d => d.EnsureCardsCanBeChanged()).Should().Throw<InvalidStateTransitionException>()
            .Where(e => e.FromState == "Archived");

        deck.Unarchive(Now);
        deck.IsArchived.Should().BeFalse();
        deck.Invoking(d => d.Unarchive(Now)).Should().Throw<InvalidStateTransitionException>();
        deck.Invoking(d => d.EnsureCardsCanBeChanged()).Should().NotThrow();
    }

    [Fact]
    public void ArchivedDeck_RefusesMaterialChanges()
    {
        var deck = Deck.Create(Guid.NewGuid(), "Deck", null, null, DateTimeOffset.UnixEpoch);
        deck.EnsureMaterialsCanBeChanged();

        deck.Archive(DateTimeOffset.UnixEpoch);

        FluentActions.Invoking(deck.EnsureMaterialsCanBeChanged).Should().Throw<InvalidStateTransitionException>()
            .Which.Action.Should().Be("ChangeMaterials");
    }
}
