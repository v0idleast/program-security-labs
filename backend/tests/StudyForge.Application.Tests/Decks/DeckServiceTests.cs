using StudyForge.Application.Auditing;
using StudyForge.Application.Decks;
using StudyForge.Application.Tests.Auditing;
using StudyForge.Application.Tests.Documents;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Tests.Decks;

public sealed class DeckServiceTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryCards _cards = new();
    private readonly InMemoryDocuments _documents = new();
    private readonly FakeFileStorage _storage = new();
    private readonly InMemoryAuditLog _audit = new();
    private readonly DeckService _service;

    public DeckServiceTests()
    {
        _service = new DeckService(_decks, _cards, _documents, _storage, new AuditTrail(_audit, _clock), _user, _clock);
    }

    [Fact]
    public async Task Create_AssignsCallerAsOwner_AndSaves()
    {
        var dto = await _service.CreateAsync(new SaveDeckRequest("Physics", "PHY", ["Exam"]), default);

        var stored = _decks.Items.Should().ContainSingle().Subject;
        stored.OwnerId.Should().Be(_user.Id);
        stored.CreatedAt.Should().Be(_clock.UtcNow);
        dto.Tags.Should().Equal("exam");
        _decks.Saves.Should().Be(1);
    }

    [Fact]
    public async Task List_ReturnsOnlyCallersDecksOfTheRequestedState_NewestChangeFirst()
    {
        var older = await _service.CreateAsync(new SaveDeckRequest("Older", null, null), default);
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        var newer = await _service.CreateAsync(new SaveDeckRequest("Newer", null, null), default);
        var archived = await _service.CreateAsync(new SaveDeckRequest("Archived", null, null), default);
        await _service.ArchiveAsync(archived.Id, default);
        _decks.Add(Deck.Create(Guid.NewGuid(), "Someone else's", null, null, _clock.UtcNow));

        (await _service.ListAsync(archived: false, default)).Select(d => d.Id).Should().Equal(newer.Id, older.Id);
        (await _service.ListAsync(archived: true, default)).Select(d => d.Id).Should().Equal(archived.Id);
    }

    [Fact]
    public async Task Get_CountsCardsPerStatus_ExcludingRejectedFromTotal()
    {
        var deck = await _service.CreateAsync(new SaveDeckRequest("Deck", null, null), default);
        _cards.Add(BasicCard.Create(deck.Id, CardOrigin.Manual, "Q", "A", null, _clock.UtcNow));
        var rejected = BasicCard.Create(deck.Id, CardOrigin.Ai, "Q", "A", null, _clock.UtcNow);
        rejected.Reject(_clock.UtcNow);
        _cards.Add(rejected);
        _cards.Add(BasicCard.Create(deck.Id, CardOrigin.Ai, "Q", "A", null, _clock.UtcNow));

        var dto = await _service.GetAsync(deck.Id, default);

        dto.CardCount.Should().Be(2);
        dto.CardCounts[CardStatus.New].Should().Be(1);
        dto.CardCounts[CardStatus.Draft].Should().Be(1);
        dto.CardCounts[CardStatus.Rejected].Should().Be(1);
        dto.CardCounts[CardStatus.Mature].Should().Be(0);
    }

    [Fact]
    public async Task EveryOperationOnAnotherUsersDeck_IsNotFound()
    {
        var foreign = Deck.Create(Guid.NewGuid(), "Foreign", null, null, _clock.UtcNow);
        _decks.Add(foreign);
        var request = new SaveDeckRequest("Hacked", null, null);

        var operations = new Func<Task>[]
        {
            () => _service.GetAsync(foreign.Id, default),
            () => _service.UpdateAsync(foreign.Id, request, default),
            () => _service.ArchiveAsync(foreign.Id, default),
            () => _service.UnarchiveAsync(foreign.Id, default),
            () => _service.DeleteAsync(foreign.Id, default),
        };

        foreach (var operation in operations)
        {
            await operation.Should().ThrowAsync<EntityNotFoundException>();
        }

        foreign.Title.Should().Be("Foreign");
        _decks.Items.Should().Contain(foreign);
        _decks.Saves.Should().Be(0);
    }

    [Fact]
    public async Task Delete_RemovesDeck()
    {
        var deck = await _service.CreateAsync(new SaveDeckRequest("Deck", null, null), default);

        await _service.DeleteAsync(deck.Id, default);

        _decks.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_RemovesTheStoredFilesOfItsMaterials_AfterSaving()
    {
        var deck = await _service.CreateAsync(new SaveDeckRequest("Deck", null, null), default);
        var other = await _service.CreateAsync(new SaveDeckRequest("Other", null, null), default);
        foreach (var (deckId, key) in new[] { (deck.Id, "u/a.pdf"), (deck.Id, "u/b.txt"), (other.Id, "u/c.txt") })
        {
            _documents.Add(Document.Create(Guid.NewGuid(), deckId, key, DocumentFileType.PlainText, false, 10, key, _clock.UtcNow));
            _storage.Files[key] = [1];
        }

        await _service.DeleteAsync(deck.Id, default);

        _storage.Deleted.Should().BeEquivalentTo("u/a.pdf", "u/b.txt");
        _storage.Files.Keys.Should().Equal("u/c.txt");
        _decks.Saves.Should().Be(3);
    }

    [Fact]
    public async Task Update_OfArchivedDeck_IsAnInvalidTransition()
    {
        var deck = await _service.CreateAsync(new SaveDeckRequest("Deck", null, null), default);
        await _service.ArchiveAsync(deck.Id, default);

        var act = () => _service.UpdateAsync(deck.Id, new SaveDeckRequest("New", null, null), default);

        await act.Should().ThrowAsync<InvalidStateTransitionException>();
    }
}
