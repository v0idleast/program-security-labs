using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Groups;

namespace StudyForge.Domain.Tests.Groups;

public sealed class StudyGroupTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private readonly StudyGroup _group;

    public StudyGroupTests()
    {
        _group = StudyGroup.Create(_owner, "  Biology  ", Now);
        _group.Join(_member, Now);
    }

    private static Deck DeckOf(Guid ownerId) => Deck.Create(ownerId, "Cells", null, null, Now);

    private Deck Share(Guid ownerId)
    {
        var deck = DeckOf(ownerId);
        _group.ShareDeck(deck, ownerId, Now);
        return deck;
    }

    [Fact]
    public void Create_MakesTheCreatorOwnerAndOnlyMember()
    {
        var group = StudyGroup.Create(_owner, " Biology ", Now);

        group.Name.Should().Be("Biology");
        group.Members.Should().ContainSingle().Which.UserId.Should().Be(_owner);
        group.RoleOf(_owner).Should().Be(GroupRole.Owner);
        group.JoinCode.Should().HaveLength(JoinCode.Length);
        group.SharedDecks.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_IsRequired(string name)
    {
        var create = () => StudyGroup.Create(_owner, name, Now);
        var rename = () => _group.Rename(_owner, name, Now);

        create.Should().Throw<DomainValidationException>().Which.Field.Should().Be("name");
        rename.Should().Throw<DomainValidationException>();
        _group.Name.Should().Be("Biology");
    }

    [Fact]
    public void Name_HasAMaximumLength()
    {
        var act = () => _group.Rename(_owner, new string('x', StudyGroup.NameMaxLength + 1), Now);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void RoleOf_DistinguishesOwnerMemberAndOutsider()
    {
        _group.RoleOf(_owner).Should().Be(GroupRole.Owner);
        _group.RoleOf(_member).Should().Be(GroupRole.Member);
        _group.RoleOf(_outsider).Should().BeNull();
    }

    [Fact]
    public void OwnerOnlyActions_AreDeniedToMembers_AndHiddenFromOutsiders()
    {
        var actions = new Action<Guid>[]
        {
            actor => _group.Rename(actor, "Hacked", Now),
            actor => _group.ReplaceJoinCode(actor, Now),
            actor => _group.RemoveMember(actor, _member, Now),
            actor => _group.RemoveMember(actor, _owner, Now),
            actor => _group.EnsureOwner(actor),
        };
        var (code, version) = (_group.JoinCode, _group.Version);

        foreach (var action in actions)
        {
            FluentActions.Invoking(() => action(_member)).Should().Throw<AccessDeniedException>();
            FluentActions.Invoking(() => action(_outsider)).Should().Throw<EntityNotFoundException>();
        }

        _group.Name.Should().Be("Biology");
        _group.JoinCode.Should().Be(code);
        _group.Members.Should().HaveCount(2);
        _group.Version.Should().Be(version);
    }

    [Fact]
    public void Join_Twice_IsAConflict()
    {
        FluentActions.Invoking(() => _group.Join(_member, Now)).Should().Throw<DomainConflictException>();
        FluentActions.Invoking(() => _group.Join(_owner, Now)).Should().Throw<DomainConflictException>();
        _group.Members.Should().HaveCount(2);
    }

    [Fact]
    public void Join_FullGroup_IsAConflict()
    {
        while (_group.Members.Count < StudyGroup.MaxMembers)
        {
            _group.Join(Guid.NewGuid(), Now);
        }

        FluentActions.Invoking(() => _group.Join(_outsider, Now)).Should().Throw<DomainConflictException>().WithMessage("*full*");
    }

    [Fact]
    public void Leave_EndsTheMembersSharesOnly()
    {
        var kept = Share(_owner);
        Share(_member);

        _group.Leave(_member, Now);

        _group.RoleOf(_member).Should().BeNull();
        _group.SharedDecks.Should().ContainSingle().Which.DeckId.Should().Be(kept.Id);
    }

    [Fact]
    public void Leave_IsNotPossibleForOwnerOrOutsider()
    {
        FluentActions.Invoking(() => _group.Leave(_owner, Now)).Should().Throw<DomainConflictException>();
        FluentActions.Invoking(() => _group.Leave(_outsider, Now)).Should().Throw<EntityNotFoundException>();
        _group.Members.Should().HaveCount(2);
    }

    [Fact]
    public void RemoveMember_EndsTheirSharesAndReplacesTheJoinCode()
    {
        Share(_member);
        var oldCode = _group.JoinCode;

        _group.RemoveMember(_owner, _member, Now);

        _group.RoleOf(_member).Should().BeNull();
        _group.SharedDecks.Should().BeEmpty();
        _group.JoinCode.Should().NotBe(oldCode);
    }

    [Fact]
    public void RemoveMember_OfOwnerOrStranger_IsRefused()
    {
        FluentActions.Invoking(() => _group.RemoveMember(_owner, _owner, Now)).Should().Throw<DomainConflictException>();
        FluentActions.Invoking(() => _group.RemoveMember(_owner, _outsider, Now)).Should().Throw<EntityNotFoundException>();
        _group.Members.Should().HaveCount(2);
    }

    [Fact]
    public void ShareDeck_IsOpenToEveryMemberForOwnDecks()
    {
        Share(_owner);
        Share(_member);

        _group.SharedDecks.Select(s => s.OwnerId).Should().Equal(_owner, _member);
    }

    [Fact]
    public void ShareDeck_OfSomeoneElse_IsNotFound_EvenForTheGroupOwner()
    {
        FluentActions.Invoking(() => _group.ShareDeck(DeckOf(_member), _owner, Now)).Should().Throw<EntityNotFoundException>();
        FluentActions.Invoking(() => _group.ShareDeck(DeckOf(_outsider), _member, Now)).Should().Throw<EntityNotFoundException>();
        FluentActions.Invoking(() => _group.ShareDeck(DeckOf(_outsider), _outsider, Now)).Should().Throw<EntityNotFoundException>();
        _group.SharedDecks.Should().BeEmpty();
    }

    [Fact]
    public void ShareDeck_ArchivedOrAlreadyShared_IsAConflict()
    {
        var deck = Share(_member);
        var archived = DeckOf(_member);
        archived.Archive(Now);

        FluentActions.Invoking(() => _group.ShareDeck(deck, _member, Now)).Should().Throw<DomainConflictException>();
        FluentActions.Invoking(() => _group.ShareDeck(archived, _member, Now)).Should().Throw<DomainConflictException>();
        _group.SharedDecks.Should().ContainSingle();
    }

    [Fact]
    public void UnshareDeck_IsAllowedForDeckOwnerAndGroupOwner()
    {
        var first = Share(_member);
        var second = Share(_member);

        _group.UnshareDeck(first.Id, _member, Now);
        _group.UnshareDeck(second.Id, _owner, Now);

        _group.SharedDecks.Should().BeEmpty();
    }

    [Fact]
    public void UnshareDeck_OfAnotherMember_IsDenied()
    {
        var deck = Share(_owner);

        FluentActions.Invoking(() => _group.UnshareDeck(deck.Id, _member, Now)).Should().Throw<AccessDeniedException>();
        FluentActions.Invoking(() => _group.UnshareDeck(deck.Id, _outsider, Now)).Should().Throw<EntityNotFoundException>();
        FluentActions.Invoking(() => _group.UnshareDeck(Guid.NewGuid(), _owner, Now)).Should().Throw<EntityNotFoundException>();
        _group.SharedDecks.Should().ContainSingle();
    }

    [Fact]
    public void EveryChange_RaisesTheVersion()
    {
        var deck = DeckOf(_member);
        var changes = new Action[]
        {
            () => _group.Rename(_owner, "New", Now),
            () => _group.ReplaceJoinCode(_owner, Now),
            () => _group.ShareDeck(deck, _member, Now),
            () => _group.UnshareDeck(deck.Id, _member, Now),
            () => _group.Leave(_member, Now),
            () => _group.Join(_member, Now),
            () => _group.RemoveMember(_owner, _member, Now),
        };

        foreach (var change in changes)
        {
            var before = _group.Version;
            change();
            _group.Version.Should().Be(before + 1);
        }
    }
}
