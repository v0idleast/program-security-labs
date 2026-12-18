using StudyForge.Application.Cards;
using StudyForge.Application.Tests.Documents;
using StudyForge.Application.Tests.Quizzes;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Tests.Decks;

public sealed class CardServiceTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryCards _cards = new();
    private readonly CardService _service;
    private readonly Deck _deck;

    public CardServiceTests()
    {
        _service = new CardService(_cards, _decks, new InMemoryChunks(), new InMemoryDocuments(), new InMemoryQuizzes(), _user, _clock);
        _deck = Deck.Create(_user.Id, "Mine", null, null, _clock.UtcNow);
        _decks.Add(_deck);
    }

    public static TheoryData<CardContent, CardKind, string, string> Contents => new()
    {
        { new BasicCardContent("Q?", "A"), CardKind.Basic, "Q?", "A" },
        { new ClozeCardContent("Water is {{c1::H2O}}."), CardKind.Cloze, "Water is [...].", "Water is H2O." },
        { new MultipleChoiceCardContent("Pick", ["x", "y"], 1), CardKind.MultipleChoice, "Pick", "y" },
    };

    [Theory]
    [MemberData(nameof(Contents))]
    public async Task Create_BuildsTheMatchingSubclassAsNewManualCard(CardContent content, CardKind kind, string front, string back)
    {
        var dto = await _service.CreateAsync(new CreateCardRequest(_deck.Id, content, "note"), default);

        dto.Kind.Should().Be(kind);
        dto.Status.Should().Be(CardStatus.New);
        dto.Origin.Should().Be(CardOrigin.Manual);
        dto.Front.Should().Be(front);
        dto.Back.Should().Be(back);
        dto.Content.Should().BeEquivalentTo(content, o => o.RespectingRuntimeTypes());
        _cards.Items.Should().ContainSingle().Which.Kind.Should().Be(kind);
    }

    [Fact]
    public async Task Create_WithoutKind_ReportsKindField()
    {
        var act = () => _service.CreateAsync(new CreateCardRequest(_deck.Id, new CardContent(), null), default);

        (await act.Should().ThrowAsync<DomainValidationException>()).Which.Field.Should().Be("kind");
        _cards.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_InForeignDeck_IsNotFound_AndInArchivedDeck_IsInvalid()
    {
        var foreign = Deck.Create(Guid.NewGuid(), "Foreign", null, null, _clock.UtcNow);
        _decks.Add(foreign);
        await FluentActions.Invoking(() => _service.CreateAsync(new CreateCardRequest(foreign.Id, new BasicCardContent("Q", "A"), null), default))
            .Should().ThrowAsync<EntityNotFoundException>();

        _deck.Archive(_clock.UtcNow);
        await FluentActions.Invoking(() => _service.CreateAsync(new CreateCardRequest(_deck.Id, new BasicCardContent("Q", "A"), null), default))
            .Should().ThrowAsync<InvalidStateTransitionException>();
        _cards.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CardsOfForeignDecks_AreNotFound()
    {
        var foreign = Deck.Create(Guid.NewGuid(), "Foreign", null, null, _clock.UtcNow);
        _decks.Add(foreign);
        var card = BasicCard.Create(foreign.Id, CardOrigin.Ai, "Q", "A", null, _clock.UtcNow);
        _cards.Add(card);

        var operations = new Func<Task>[]
        {
            () => _service.GetAsync(card.Id, default),
            () => _service.UpdateAsync(card.Id, new UpdateCardRequest(new BasicCardContent("x", "y"), null), default),
            () => _service.AcceptAsync(card.Id, default),
            () => _service.RejectAsync(card.Id, default),
            () => _service.DeleteAsync(card.Id, default),
            () => _service.ListAsync(foreign.Id, null, default),
            () => _service.BulkAcceptAsync(new BulkAcceptRequest(foreign.Id, null), default),
        };

        foreach (var operation in operations)
        {
            await operation.Should().ThrowAsync<EntityNotFoundException>();
        }

        card.Status.Should().Be(CardStatus.Draft);
        _cards.Items.Should().Contain(card);
    }

    [Fact]
    public async Task Update_WithAnotherKind_IsRejected()
    {
        var card = await _service.CreateAsync(new CreateCardRequest(_deck.Id, new BasicCardContent("Q", "A"), null), default);

        var act = () => _service.UpdateAsync(card.Id, new UpdateCardRequest(new ClozeCardContent("{{c1::x}}"), null), default);

        (await act.Should().ThrowAsync<DomainValidationException>()).Which.Field.Should().Be("kind");
    }

    [Fact]
    public async Task BulkAccept_AcceptsOnlyDraftsOfTheDeck()
    {
        var drafts = Enumerable.Range(0, 3).Select(_ => BasicCard.Create(_deck.Id, CardOrigin.Ai, "Q", "A", null, _clock.UtcNow)).ToList();
        drafts.ForEach(_cards.Add);
        var manual = BasicCard.Create(_deck.Id, CardOrigin.Manual, "Q", "A", null, _clock.UtcNow);
        _cards.Add(manual);
        var otherDeck = Deck.Create(_user.Id, "Other", null, null, _clock.UtcNow);
        _decks.Add(otherDeck);
        var elsewhere = BasicCard.Create(otherDeck.Id, CardOrigin.Ai, "Q", "A", null, _clock.UtcNow);
        _cards.Add(elsewhere);

        var some = await _service.BulkAcceptAsync(new BulkAcceptRequest(_deck.Id, [drafts[0].Id, manual.Id, elsewhere.Id, drafts[0].Id]), default);
        some.Accepted.Should().Be(1);
        elsewhere.Status.Should().Be(CardStatus.Draft);

        var rest = await _service.BulkAcceptAsync(new BulkAcceptRequest(_deck.Id, null), default);
        rest.Accepted.Should().Be(2);
        drafts.Should().OnlyContain(c => c.Status == CardStatus.New);
    }

    [Fact]
    public async Task List_FiltersByStatus_NewestFirst()
    {
        var first = await _service.CreateAsync(new CreateCardRequest(_deck.Id, new BasicCardContent("1", "A"), null), default);
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        var second = await _service.CreateAsync(new CreateCardRequest(_deck.Id, new BasicCardContent("2", "A"), null), default);
        await _service.SuspendAsync(first.Id, default);

        (await _service.ListAsync(_deck.Id, null, default)).Select(c => c.Id).Should().Equal(second.Id, first.Id);
        (await _service.ListAsync(_deck.Id, CardStatus.Suspended, default)).Select(c => c.Id).Should().Equal(first.Id);

        (await _service.UnsuspendAsync(first.Id, default)).Status.Should().Be(CardStatus.New);
    }
}
