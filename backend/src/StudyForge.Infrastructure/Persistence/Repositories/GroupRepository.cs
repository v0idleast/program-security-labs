using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Groups;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Groups;

namespace StudyForge.Infrastructure.Persistence.Repositories;

internal sealed class GroupRepository(StudyForgeDbContext db) : EfRepository<StudyGroup>(db), IGroupRepository
{
    private const int SqliteConstraint = 19;

    private static readonly long SlotsPerDay = TimeSpan.FromDays(1).Ticks / TimeSlot.Length.Ticks;

    public Task<StudyGroup?> FindWithContentsAsync(Guid groupId, CancellationToken cancellationToken) =>
        WithContents().SingleOrDefaultAsync(g => g.Id == groupId, cancellationToken);

    public Task<StudyGroup?> FindByJoinCodeAsync(string joinCode, CancellationToken cancellationToken) =>
        WithContents().SingleOrDefaultAsync(g => g.JoinCode == joinCode, cancellationToken);

    public async Task<IReadOnlyList<GroupRow>> ListByMemberAsync(Guid userId, CancellationToken cancellationToken) =>
        await Set
            .Where(g => g.Members.Any(m => m.UserId == userId))
            .Select(g => new GroupRow(
                g.Id,
                g.Name,
                g.OwnerId,
                g.Members.Count,
                g.SharedDecks.Count(s => Db.Decks.Any(d =>
                    d.Id == s.DeckId && (d.OwnerId == userId || (!d.IsArchived && !Db.Users.Any(u => u.Id == d.OwnerId && u.IsBlocked)))))))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> ListMemberNamesAsync(Guid groupId, CancellationToken cancellationToken) =>
        await (
                from member in Db.GroupMembers
                join user in Db.Users on member.UserId equals user.Id
                where member.GroupId == groupId
                select new { user.Id, user.DisplayName })
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

    public async Task<IReadOnlyList<SharedDeckRow>> ListSharedDecksAsync(
        Guid groupId, Guid viewerId, Guid? deckId, CancellationToken cancellationToken)
    {
        var rows = await (
                from share in Db.SharedDecks
                join deck in Db.Decks on share.DeckId equals deck.Id
                join owner in Db.Users on deck.OwnerId equals owner.Id
                where share.GroupId == groupId && (deckId == null || deck.Id == deckId)
                      && ((!deck.IsArchived && !owner.IsBlocked) || deck.OwnerId == viewerId)
                      && Db.GroupMembers.Any(m => m.GroupId == groupId && m.UserId == viewerId)
                select new
                {
                    deck,
                    owner.DisplayName,
                    share.SharedAt,
                    Cards = Db.Cards.Count(c => c.DeckId == deck.Id && c.Status != CardStatus.Draft && c.Status != CardStatus.Rejected),
                    CopyId = Db.Decks.Where(d => d.OwnerId == viewerId && d.SourceDeckId == deck.Id).Select(d => (Guid?)d.Id).FirstOrDefault(),
                })
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new SharedDeckRow(r.deck, r.DisplayName, r.SharedAt, r.Cards, r.CopyId))];
    }

    public Task<bool> IsSharedWithAsync(Guid deckId, Guid userId, CancellationToken cancellationToken) =>
        Db.SharedDecks.AnyAsync(
            s => s.DeckId == deckId && Db.GroupMembers.Any(m => m.GroupId == s.GroupId && m.UserId == userId)
                && !Db.Users.Any(u => u.Id == s.OwnerId && u.IsBlocked),
            cancellationToken);

    public async Task<IReadOnlyList<MemberStudyRow>> ListStudyAsync(Guid groupId, DateOnly weekStart, CancellationToken cancellationToken)
    {
        // Counted per UTC day: the slot number is the number of 15-minute steps since day 0.
        var days = await Db.ReviewLogs
            .Where(l => Db.GroupMembers.Any(m => m.GroupId == groupId && m.UserId == l.UserId))
            .GroupBy(l => new { l.UserId, Day = TimeSlot.Of(l.ReviewedAt) / SlotsPerDay })
            .Select(g => new { g.Key.UserId, g.Key.Day, Count = g.Count() })
            .ToListAsync(cancellationToken);
        return [.. days
            .Select(d => (d.UserId, Day: DateOnly.FromDayNumber((int)d.Day), d.Count))
            .GroupBy(d => d.UserId)
            .Select(g => new MemberStudyRow(g.Key, g.Where(d => d.Day >= weekStart).Sum(d => d.Count), [.. g.Select(d => d.Day)]))];
    }

    public override async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint })
        {
            // The group changed since it was loaded, or a shared deck was deleted at the same moment.
            Db.ChangeTracker.Clear();
            throw new ConcurrentChangeException("The group was changed at the same moment. Try again.");
        }
    }

    private IQueryable<StudyGroup> WithContents() => Set.Include(g => g.Members).Include(g => g.SharedDecks).AsSplitQuery();
}
