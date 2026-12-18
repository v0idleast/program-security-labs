using System.Globalization;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Reviews;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Reviews;

/// <summary>
/// Review-session use cases: building the queue of cards due today and recording a grade.
/// </summary>
/// <remarks>
/// <para>Which cards are reviewed: only the caller's own cards in active (not archived) decks whose
/// status is New, Learning or Mature. Drafts, rejected and suspended cards never appear.</para>
/// <para>The algorithm is whatever <see cref="IReviewScheduler"/> is configured (SM-2 by default);
/// this service does not know which one it is.</para>
/// <para>A review is accepted only while the card is due. Every review moves the due date at least
/// one day ahead, so submitting the same review twice (double click, retry after a timeout) gives
/// HTTP 409 instead of counting twice; truly simultaneous submissions are stopped by the review
/// state's concurrency version.</para>
/// </remarks>
public sealed class ReviewService(
    IReviewStateRepository states,
    IReviewLogRepository logs,
    ICardRepository cards,
    IDeckRepository decks,
    IReviewScheduler scheduler,
    ReviewSettings settings,
    ICurrentUser currentUser,
    IClock clock)
{
    private static readonly ReviewGrade[] ButtonGrades =
        [ReviewGrade.Again, ReviewGrade.Hard, ReviewGrade.Good, ReviewGrade.Easy];

    /// <summary>
    /// Returns the cards to review now — due cards first, then up to the remaining daily number of
    /// new cards — for all of the caller's decks or one of them.
    /// </summary>
    /// <param name="deckId">Only this deck.</param>
    /// <param name="timeZone">IANA time zone of the student, which decides what "today" is; UTC when missing.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="EntityNotFoundException"><paramref name="deckId"/> is not a deck of the caller.</exception>
    /// <exception cref="DomainValidationException">The time zone is unknown.</exception>
    public async Task<ReviewQueueDto> GetQueueAsync(Guid? deckId, string? timeZone, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var calendar = StudyCalendars.For(timeZone);
        if (deckId is { } id)
        {
            await DeckService.GetOwnedAsync(decks, userId, id, cancellationToken);
        }

        var now = clock.UtcNow;
        var newLeft = await NewCardsLeftTodayAsync(userId, calendar, now, cancellationToken);
        var due = await states.ListDueAsync(userId, deckId, calendar.EndOfDay(now), settings.MaxDueCards, cancellationToken);
        var fresh = newLeft > 0
            ? await states.ListNewAsync(userId, deckId, newLeft, cancellationToken)
            : [];

        return new ReviewQueueDto(
            scheduler.Kind,
            due.Count,
            fresh.Count,
            settings.NewCardsPerDay,
            newLeft,
            [.. due.Concat(fresh).Select(ToDto)]);
    }

    /// <summary>Records the grade for a due card and reschedules it.</summary>
    /// <exception cref="DomainValidationException">The grade is outside 0–5, or the time zone is unknown.</exception>
    /// <exception cref="EntityNotFoundException">No such card of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The card is not reviewable (draft, rejected,
    /// suspended) or its deck is archived.</exception>
    /// <exception cref="ConflictException">The card is not due (already reviewed), or the daily
    /// new-card limit is reached.</exception>
    public async Task<ReviewResultDto> SubmitAsync(SubmitReviewRequest request, CancellationToken cancellationToken)
    {
        var grade = ReviewGrade.From(request.Grade);
        var calendar = StudyCalendars.For(request.TimeZone);
        var userId = currentUser.UserId;
        var (card, deck) = await GetOwnedCardAsync(request.CardId, userId, cancellationToken);

        deck.EnsureCardsCanBeChanged();
        if (!card.IsReviewable)
        {
            throw new InvalidStateTransitionException(nameof(Card), card.Status.ToString(), "Review");
        }

        var now = clock.UtcNow;
        var state = await states.FindByCardIdAsync(card.Id, cancellationToken);
        if (state is null)
        {
            if (await NewCardsLeftTodayAsync(userId, calendar, now, cancellationToken) <= 0)
            {
                throw new ConflictException(
                    $"You have reached today's limit of {settings.NewCardsPerDay} new cards. Come back tomorrow.");
            }

            state = ReviewState.StartFor(card.Id, now);
            states.Add(state);
        }
        else if (!state.IsDue(now, calendar))
        {
            throw new ConflictException(
                $"This card is not due until {calendar.DateOf(state.DueAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}. It has probably been reviewed already.");
        }

        var outcome = state.Apply(scheduler, grade, now, calendar);
        card.RecordReview(outcome.IntervalDays, outcome.Lapsed, now);
        logs.Add(ReviewLog.Record(state, deck.Id, userId, grade, outcome, scheduler.Kind, request.ElapsedMs, now));
        await states.SaveChangesAsync(cancellationToken);

        return new ReviewResultDto(
            card.Id,
            grade.Value,
            card.Status,
            outcome.PreviousIntervalDays,
            state.IntervalDays,
            state.EaseFactor,
            state.Repetitions,
            state.DueAt);
    }

    private async Task<int> NewCardsLeftTodayAsync(
        Guid userId, StudyCalendar calendar, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var startedToday = await logs.CountNewCardsReviewedSinceAsync(userId, calendar.StartOf(calendar.DateOf(now)), cancellationToken);
        return Math.Max(0, settings.NewCardsPerDay - startedToday);
    }

    private async Task<(Card Card, Deck Deck)> GetOwnedCardAsync(Guid cardId, Guid userId, CancellationToken cancellationToken)
    {
        var card = await cards.FindByIdAsync(cardId, cancellationToken);
        var deck = card is null ? null : await decks.FindByIdAsync(card.DeckId, cancellationToken);
        return card is not null && deck is not null && deck.IsOwnedBy(userId)
            ? (card, deck)
            : throw new EntityNotFoundException(nameof(Card), cardId);
    }

    private DueCardDto ToDto(ReviewCandidate candidate)
    {
        var (card, deck, state) = candidate;
        var scheduling = state?.Scheduling ?? SchedulingState.Initial;
        return new DueCardDto(
            card.Id,
            deck.Id,
            deck.Title,
            card.Kind,
            card.Status,
            card.Front,
            card.Back,
            card.Explanation,
            CardContent.From(card),
            state is null,
            scheduling.IntervalDays,
            scheduling.EaseFactor,
            scheduling.Repetitions,
            state?.DueAt,
            [.. ButtonGrades.Select(g => new GradePreviewDto(g.Value, scheduler.Schedule(scheduling, g).IntervalDays))]);
    }
}
