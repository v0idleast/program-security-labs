using StudyForge.Application.Exceptions;
using StudyForge.Application.Reviews;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Tests.Reviews;

public sealed class ReviewServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly FixedClock _clock = new(Start);
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryCards _cards = new();
    private readonly InMemoryReviewStates _states;
    private readonly InMemoryReviewLogs _logs = new();
    private readonly ReviewSettings _settings = new() { NewCardsPerDay = 20 };
    private readonly Deck _deck;

    public ReviewServiceTests()
    {
        _states = new InMemoryReviewStates(_cards, _decks);
        _deck = AddDeck(_user.Id);
    }

    private ReviewService Service(IReviewScheduler? scheduler = null) =>
        new(_states, _logs, _cards, _decks, scheduler ?? new Sm2Scheduler(), _settings, _user, _clock);

    private Deck AddDeck(Guid owner, string title = "Biology")
    {
        var deck = Deck.Create(owner, title, null, null, Start);
        _decks.Add(deck);
        return deck;
    }

    private BasicCard AddCard(Deck deck, string question = "Q?", CardOrigin origin = CardOrigin.Manual)
    {
        var card = BasicCard.Create(deck.Id, origin, question, "A", null, _clock.UtcNow);
        _cards.Add(card);
        _clock.UtcNow = _clock.UtcNow.AddSeconds(1); // distinct creation times → stable order
        return card;
    }

    private Task<ReviewResultDto> Grade(Card card, ReviewGrade grade, ReviewService? service = null) =>
        (service ?? Service()).SubmitAsync(new SubmitReviewRequest(card.Id, grade.Value, 1500), default);

    [Fact]
    public async Task Queue_ContainsOnlyReviewableCardsOfActiveOwnDecks()
    {
        var newCard = AddCard(_deck, "new");
        var draft = AddCard(_deck, "draft", CardOrigin.Ai);
        var rejected = AddCard(_deck, "rejected", CardOrigin.Ai);
        rejected.Reject(Start);
        var suspended = AddCard(_deck, "suspended");
        suspended.Suspend(Start);
        var archivedDeck = AddDeck(_user.Id, "Old");
        AddCard(archivedDeck, "archived");
        archivedDeck.Archive(Start);
        AddCard(AddDeck(Guid.NewGuid(), "Foreign"), "foreign");

        var queue = await Service().GetQueueAsync(null, null, default);

        queue.Cards.Should().ContainSingle().Which.CardId.Should().Be(newCard.Id);
        queue.Cards.Select(c => c.Front).Should().NotContain([draft.Front, "rejected", "suspended", "archived", "foreign"]);
        queue.NewCount.Should().Be(1);
        queue.DueCount.Should().Be(0);
        queue.Scheduler.Should().Be(ReviewSchedulerKind.Sm2);
    }

    [Fact]
    public async Task Queue_PutsDueCardsFirst_MostOverdueFirst_ThenNewCardsOldestFirst()
    {
        var a = AddCard(_deck, "a");
        var b = AddCard(_deck, "b");
        var c = AddCard(_deck, "c");
        await Grade(a, ReviewGrade.Good);  // due in 1 day
        await Grade(b, ReviewGrade.Again); // due in 1 day, reviewed later → due later
        _clock.UtcNow = Start.AddDays(3);

        var queue = await Service().GetQueueAsync(null, null, default);

        queue.Cards.Select(x => x.Front).Should().Equal("a", "b", "c");
        queue.DueCount.Should().Be(2);
        queue.NewCount.Should().Be(1);
        queue.Cards[0].IsNew.Should().BeFalse();
        queue.Cards[0].DueAt.Should().NotBeNull();
        queue.Cards[2].IsNew.Should().BeTrue();
        queue.Cards[2].DueAt.Should().BeNull();
    }

    [Fact]
    public async Task Queue_ShowsTheIntervalEachButtonWouldGive()
    {
        AddCard(_deck);

        var card = (await Service().GetQueueAsync(null, null, default)).Cards.Single();
        var leitnerCard = (await Service(new LeitnerScheduler()).GetQueueAsync(null, null, default)).Cards.Single();

        card.Grades.Should().Equal(new GradePreviewDto(1, 1), new GradePreviewDto(3, 1), new GradePreviewDto(4, 1), new GradePreviewDto(5, 1));
        leitnerCard.Grades.Select(g => g.IntervalDays).Should().Equal(1, 3, 3, 3);
    }

    [Fact]
    public async Task Queue_ForOneDeck_ChecksOwnership_AndFiltersByDeck()
    {
        var other = AddDeck(_user.Id, "Chemistry");
        AddCard(_deck, "bio");
        AddCard(other, "chem");
        var foreign = AddDeck(Guid.NewGuid());

        (await Service().GetQueueAsync(other.Id, null, default)).Cards.Should().ContainSingle().Which.DeckTitle.Should().Be("Chemistry");
        await FluentActions.Invoking(() => Service().GetQueueAsync(foreign.Id, null, default)).Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public async Task Queue_LimitsNewCardsPerDay()
    {
        _settings.NewCardsPerDay = 2;
        var cards = Enumerable.Range(0, 4).Select(i => AddCard(_deck, $"card {i}")).ToList();

        (await Service().GetQueueAsync(null, null, default)).NewCount.Should().Be(2);
        await Grade(cards[0], ReviewGrade.Good);
        var queue = await Service().GetQueueAsync(null, null, default);
        queue.NewCount.Should().Be(1);
        queue.NewCardsLeftToday.Should().Be(1);
        await Grade(cards[1], ReviewGrade.Good);

        var exhausted = await Service().GetQueueAsync(null, null, default);
        exhausted.NewCount.Should().Be(0);
        exhausted.NewCardsLeftToday.Should().Be(0);
        await FluentActions.Invoking(() => Grade(cards[2], ReviewGrade.Good)).Should().ThrowAsync<ConflictException>();

        _clock.UtcNow = StudyCalendar.Utc.EndOfDay(_clock.UtcNow);
        (await Service().GetQueueAsync(null, null, default)).NewCardsLeftToday.Should().Be(2);
    }

    [Fact]
    public async Task Submit_SchedulesWithSm2_UpdatesCardLifecycle_AndLogsTheReview()
    {
        var card = AddCard(_deck);

        var first = await Grade(card, ReviewGrade.Good);

        first.Should().BeEquivalentTo(new { Grade = 4, Status = CardStatus.Learning, PreviousIntervalDays = 0, IntervalDays = 1, EaseFactor = 2.5, Repetitions = 1 });
        first.DueAt.Should().Be(_clock.UtcNow.AddDays(1));
        card.Status.Should().Be(CardStatus.Learning);
        var log = _logs.Items.Should().ContainSingle().Subject;
        log.Should().BeEquivalentTo(new { CardId = card.Id, UserId = _user.Id, Grade = 4, ElapsedMs = 1500, WasNew = true, Scheduler = ReviewSchedulerKind.Sm2 });
        _states.Saves.Should().Be(1);
    }

    [Fact]
    public async Task Submit_FollowsCardToMatureAndBackOnLapse()
    {
        var card = AddCard(_deck);
        var intervals = new List<int>();
        foreach (var _ in Enumerable.Range(0, 4))
        {
            var result = await Grade(card, ReviewGrade.Good);
            intervals.Add(result.IntervalDays);
            _clock.UtcNow = result.DueAt;
        }

        intervals.Should().Equal(1, 6, 15, 38);
        card.Status.Should().Be(CardStatus.Mature);

        var lapse = await Grade(card, ReviewGrade.Again);
        lapse.Status.Should().Be(CardStatus.Learning);
        lapse.IntervalDays.Should().Be(1);
        lapse.PreviousIntervalDays.Should().Be(38);
        lapse.EaseFactor.Should().Be(1.96);
        _states.Items.Single().Lapses.Should().Be(1);
        _logs.Items.Should().HaveCount(5);
    }

    [Fact]
    public async Task Submit_UsesTheConfiguredSchedulerPolymorphically()
    {
        var card = AddCard(_deck);

        var result = await Grade(card, ReviewGrade.Good, Service(new LeitnerScheduler()));

        result.IntervalDays.Should().Be(3);
        _logs.Items.Single().Scheduler.Should().Be(ReviewSchedulerKind.Leitner);
    }

    [Fact]
    public async Task Submit_SameCardTwice_IsAConflict_AndNothingIsCountedTwice()
    {
        var card = AddCard(_deck);
        await Grade(card, ReviewGrade.Good);

        await FluentActions.Invoking(() => Grade(card, ReviewGrade.Good)).Should().ThrowAsync<ConflictException>();

        _logs.Items.Should().ContainSingle();
        _states.Items.Single().ReviewCount.Should().Be(1);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    public async Task Submit_InvalidGrade_IsAValidationError(int grade)
    {
        var card = AddCard(_deck);

        var act = () => Service().SubmitAsync(new SubmitReviewRequest(card.Id, grade, 0), default);

        (await act.Should().ThrowAsync<DomainValidationException>()).Which.Field.Should().Be("grade");
        _logs.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Submit_ForeignOrMissingCard_IsNotFound()
    {
        var foreign = AddCard(AddDeck(Guid.NewGuid()));

        await FluentActions.Invoking(() => Grade(foreign, ReviewGrade.Good)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Invoking(() => Service().SubmitAsync(new SubmitReviewRequest(Guid.NewGuid(), 4, 0), default))
            .Should().ThrowAsync<EntityNotFoundException>();
        foreign.Status.Should().Be(CardStatus.New);
    }

    [Fact]
    public async Task Submit_DraftRejectedSuspendedOrArchived_IsAnInvalidTransition()
    {
        var draft = AddCard(_deck, "draft", CardOrigin.Ai);
        var rejected = AddCard(_deck, "rejected", CardOrigin.Ai);
        rejected.Reject(Start);
        var suspended = AddCard(_deck, "suspended");
        suspended.Suspend(Start);
        var archivedDeck = AddDeck(_user.Id, "Old");
        var archived = AddCard(archivedDeck);
        archivedDeck.Archive(Start);

        foreach (var card in new Card[] { draft, rejected, suspended, archived })
        {
            await FluentActions.Invoking(() => Grade(card, ReviewGrade.Good)).Should().ThrowAsync<InvalidStateTransitionException>();
        }

        _states.Items.Should().BeEmpty();
        _logs.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task UnsuspendedCard_ContinuesItsSchedule()
    {
        var card = AddCard(_deck);
        await Grade(card, ReviewGrade.Good);
        card.Suspend(_clock.UtcNow);
        _clock.UtcNow = Start.AddDays(5);

        (await Service().GetQueueAsync(null, null, default)).Cards.Should().BeEmpty();

        card.Unsuspend(_clock.UtcNow);
        var queued = (await Service().GetQueueAsync(null, null, default)).Cards.Should().ContainSingle().Subject;
        queued.IsNew.Should().BeFalse();
        queued.Repetitions.Should().Be(1);
        queued.Grades.Single(g => g.Grade == 4).IntervalDays.Should().Be(6);
    }
}
