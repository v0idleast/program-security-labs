using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Statistics;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Quizzes;
using StudyForge.Domain.Reviews;

namespace StudyForge.Infrastructure.Persistence.Repositories;

/// <summary>Statistics queries; every one is limited to the given student.</summary>
internal sealed class StatsRepository(StudyForgeDbContext db) : IStatsRepository
{
    public async Task<IReadOnlyList<ReviewActivityRow>> ListActivityAsync(
        Guid userId, Guid? deckId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        var rows = await db.ReviewLogs
            .Where(l => l.UserId == userId && l.ReviewedAt >= from && l.ReviewedAt < to && (deckId == null || l.DeckId == deckId))
            .GroupBy(l => new { Slot = TimeSlot.Of(l.ReviewedAt), l.DeckId, l.Grade })
            .Select(g => new { g.Key.Slot, g.Key.DeckId, g.Key.Grade, Count = g.Count(), Elapsed = g.Sum(l => (long)l.ElapsedMs) })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new ReviewActivityRow(TimeSlot.StartOf(r.Slot), r.DeckId, r.Grade, r.Count, r.Elapsed))];
    }

    public async Task<IReadOnlyList<DateTimeOffset>> ListActiveSlotsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var slots = await db.ReviewLogs.Where(l => l.UserId == userId).Select(l => TimeSlot.Of(l.ReviewedAt)).Distinct().ToListAsync(cancellationToken);
        return [.. slots.Select(TimeSlot.StartOf)];
    }

    public async Task<IReadOnlyList<QuizAttemptDto>> ListQuizAttemptsAsync(
        Guid userId, Guid? deckId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        // FinishedAt is stored as text, which SQLite cannot compare. A quiz is finished within 24 hours of its
        // creation, so CreatedAt narrows the rows down in SQL and the exact limits are applied here.
        var earliest = from - Quiz.TimeToFinish;
        var rows = await (
                from quiz in db.Quizzes
                join deck in db.Decks on quiz.DeckId equals deck.Id into decks
                from deck in decks.DefaultIfEmpty() // results of deleted decks count too
                where quiz.UserId == userId && quiz.Status == QuizStatus.Graded && (deckId == null || quiz.DeckId == deckId)
                      && quiz.CreatedAt >= earliest && quiz.CreatedAt < to
                select new { quiz.Id, quiz.DeckId, Title = (string?)deck.Title, quiz.Score, quiz.QuestionCount, quiz.FinishedAt })
            .ToListAsync(cancellationToken);
        return [.. rows
            .Where(r => r.FinishedAt >= from && r.FinishedAt < to)
            .OrderBy(r => r.FinishedAt)
            .Select(r => new QuizAttemptDto(r.Id, r.DeckId, r.Title, r.Score ?? 0, r.QuestionCount, r.FinishedAt!.Value))];
    }

    public async Task<DueCounts> CountDueAsync(
        Guid ownerId, Guid? deckId, DateTimeOffset endOfToday, DateTimeOffset endOfWeek, CancellationToken cancellationToken)
    {
        var due = from state in db.ReviewStates
                  join card in db.Cards on state.CardId equals card.Id
                  join deck in db.Decks on card.DeckId equals deck.Id
                  where deck.OwnerId == ownerId && !deck.IsArchived && (deckId == null || deck.Id == deckId)
                        && (card.Status == CardStatus.Learning || card.Status == CardStatus.Mature)
                        && state.DueAt < endOfWeek
                  select state.DueAt;
        return new DueCounts(await due.CountAsync(d => d < endOfToday, cancellationToken), await due.CountAsync(cancellationToken));
    }

    public async Task<IReadOnlyList<SectionGradesRow>> ListSectionGradesAsync(
        Guid userId, Guid? deckId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var rows = await (
                from log in db.ReviewLogs
                join card in db.Cards on log.CardId equals card.Id
                join deck in db.Decks on card.DeckId equals deck.Id
                join chunk in db.Chunks on card.ChunkId equals chunk.Id
                join document in db.Documents on chunk.DocumentId equals document.Id
                where log.UserId == userId && log.ReviewedAt >= since && (deckId == null || deck.Id == deckId)
                group log by new { DeckId = deck.Id, deck.Title, DocumentId = document.Id, document.FileName, chunk.Heading } into g
                select new
                {
                    g.Key.DeckId,
                    g.Key.Title,
                    g.Key.FileName,
                    g.Key.Heading,
                    Reviews = g.Count(),
                    Remembered = g.Count(l => l.Grade >= ReviewGrade.PassThreshold),
                    GradeSum = g.Sum(l => l.Grade),
                })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new SectionGradesRow(r.DeckId, r.Title, r.FileName, r.Heading, r.Reviews, r.Remembered, r.GradeSum))];
    }
}
