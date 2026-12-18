using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Decks;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Groups;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Groups;

/// <summary>
/// Study-group use cases of the signed-in student: create, join, leave, manage members, share decks, leaderboard.
/// </summary>
/// <remarks>
/// Permissions are rules of <see cref="StudyGroup"/>: outsiders get "not found", members without the needed role "access
/// denied". A change that meets another one is repeated on fresh data, so permissions are checked again.
/// </remarks>
public sealed class GroupService(
    IGroupRepository groups, IDeckRepository decks, AuditTrail audit, ICurrentUser currentUser, IClock clock)
{
    /// <summary>Shown for malformed, unknown and replaced join codes alike.</summary>
    public const string InvalidCodeMessage = "No group has this code. Ask the group owner for the current one.";

    private const int MaxAttempts = 5;

    /// <summary>Returns the caller's groups by name.</summary>
    public async Task<IReadOnlyList<GroupSummaryDto>> ListAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var rows = await groups.ListByMemberAsync(userId, cancellationToken);
        return [.. rows
            .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GroupSummaryDto(
                g.Id, g.Name, g.OwnerId == userId ? GroupRole.Owner : GroupRole.Member, g.MemberCount, g.DeckCount))];
    }

    /// <summary>Returns one of the caller's groups.</summary>
    /// <exception cref="EntityNotFoundException">No such group of the caller.</exception>
    public async Task<GroupDto> GetAsync(Guid groupId, CancellationToken cancellationToken) =>
        await ToDtoAsync(await LoadAsync(groupId, cancellationToken), cancellationToken);

    /// <summary>Creates a group owned by the caller.</summary>
    /// <exception cref="DomainValidationException">The name is invalid.</exception>
    public Task<GroupDto> CreateAsync(SaveGroupRequest request, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var group = StudyGroup.Create(currentUser.UserId, request.Name, clock.UtcNow);
        groups.Add(group);
        await groups.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(group, cancellationToken);
    });

    /// <summary>Joins the group that has the given code.</summary>
    /// <exception cref="DomainValidationException">No group has this code.</exception>
    /// <exception cref="DomainConflictException">The caller is already a member, or the group is full.</exception>
    public Task<GroupDto> JoinAsync(JoinGroupRequest request, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var code = JoinCode.Parse(request.Code);
        var group = code is null ? null : await groups.FindByJoinCodeAsync(code, cancellationToken);
        if (group is null)
        {
            throw new DomainValidationException("code", InvalidCodeMessage);
        }

        group.Join(currentUser.UserId, clock.UtcNow);
        await groups.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(group, cancellationToken);
    });

    /// <summary>Renames a group (owner).</summary>
    public Task<GroupDto> RenameAsync(Guid groupId, SaveGroupRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(groupId, group => group.Rename(currentUser.UserId, request.Name, clock.UtcNow), cancellationToken);

    /// <summary>Replaces the join code (owner); the old one stops working.</summary>
    public Task<GroupDto> ReplaceJoinCodeAsync(Guid groupId, CancellationToken cancellationToken) =>
        ChangeAsync(groupId, group => group.ReplaceJoinCode(currentUser.UserId, clock.UtcNow), cancellationToken);

    /// <summary>Removes a member (owner), ends the sharing of their decks and replaces the join code.</summary>
    public Task<GroupDto> RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken) =>
        ChangeAsync(groupId, group => group.RemoveMember(currentUser.UserId, userId, clock.UtcNow), cancellationToken);

    /// <summary>Ends the sharing of a deck (deck owner or group owner).</summary>
    public Task<GroupDto> UnshareDeckAsync(Guid groupId, Guid deckId, CancellationToken cancellationToken) =>
        ChangeAsync(groupId, group => group.UnshareDeck(deckId, currentUser.UserId, clock.UtcNow), cancellationToken);

    /// <summary>Shares one of the caller's own decks with a group.</summary>
    /// <exception cref="EntityNotFoundException">No such group or deck of the caller.</exception>
    /// <exception cref="DomainConflictException">The deck is archived or already shared here.</exception>
    public Task<GroupDto> ShareDeckAsync(Guid groupId, ShareDeckRequest request, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var group = await LoadAsync(groupId, cancellationToken);
        var deck = await decks.FindByIdAsync(request.DeckId, cancellationToken) ?? throw new EntityNotFoundException(nameof(Deck), request.DeckId);
        group.ShareDeck(deck, currentUser.UserId, clock.UtcNow);
        await groups.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(group, cancellationToken);
    });

    /// <summary>The caller leaves a group; the decks they shared there are no longer shared.</summary>
    /// <exception cref="EntityNotFoundException">No such group of the caller.</exception>
    /// <exception cref="DomainConflictException">The caller owns the group.</exception>
    public Task LeaveAsync(Guid groupId, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var group = await LoadAsync(groupId, cancellationToken);
        group.Leave(currentUser.UserId, clock.UtcNow);
        await groups.SaveChangesAsync(cancellationToken);
        return true;
    });

    /// <summary>Deletes a group (owner). Decks and the copies members made stay with their owners.</summary>
    /// <exception cref="EntityNotFoundException">No such group of the caller.</exception>
    /// <exception cref="AccessDeniedException">The caller is not the owner.</exception>
    public Task DeleteAsync(Guid groupId, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var group = await LoadAsync(groupId, cancellationToken);
        group.EnsureOwner(currentUser.UserId);
        groups.Remove(group);
        audit.Record(currentUser.UserId, AuditAction.DeleteGroup, AuditTarget.Group, group.Id);
        await groups.SaveChangesAsync(cancellationToken);
        return true;
    });

    /// <summary>
    /// Ranks the members by reviews since Monday, then by streak. Days are UTC for everybody: a time zone chosen by the viewer
    /// would let members find out at what time of day others study.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such group of the caller.</exception>
    public async Task<LeaderboardDto> GetLeaderboardAsync(Guid groupId, CancellationToken cancellationToken)
    {
        await LoadAsync(groupId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monday = Leaderboard.WeekStart(today);
        var names = await groups.ListMemberNamesAsync(groupId, cancellationToken);
        var study = (await groups.ListStudyAsync(groupId, monday, cancellationToken)).ToDictionary(s => s.UserId);

        var ranked = Leaderboard.Rank(names.Select(n => study.TryGetValue(n.Key, out var s)
            ? new MemberActivity(n.Key, n.Value, s.Reviews, StudyStreak.From(s.StudyDays, today).Current)
            : new MemberActivity(n.Key, n.Value, 0, 0)));
        return new LeaderboardDto(monday, [.. ranked.Select(r => new LeaderboardEntryDto(
            r.Rank, r.Activity.UserId, r.Activity.Name, r.Activity.Reviews, r.Activity.Streak, r.Activity.UserId == currentUser.UserId))]);
    }

    private static async Task<T> RetryAsync<T>(Func<Task<T>> work)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await work();
            }
            catch (ConcurrentChangeException) when (attempt < MaxAttempts)
            {
                // Somebody else changed the group first: look at it again and check every rule again.
            }
        }
    }

    private Task<GroupDto> ChangeAsync(Guid groupId, Action<StudyGroup> change, CancellationToken cancellationToken) => RetryAsync(async () =>
    {
        var group = await LoadAsync(groupId, cancellationToken);
        change(group);
        await groups.SaveChangesAsync(cancellationToken);
        return await ToDtoAsync(group, cancellationToken);
    });

    /// <summary>Loads a group the caller belongs to.</summary>
    private async Task<StudyGroup> LoadAsync(Guid groupId, CancellationToken cancellationToken)
    {
        var group = await groups.FindWithContentsAsync(groupId, cancellationToken) ?? throw new EntityNotFoundException("Group", groupId);
        group.EnsureMember(currentUser.UserId);
        return group;
    }

    private async Task<GroupDto> ToDtoAsync(StudyGroup group, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var role = group.EnsureMember(userId);
        var names = await groups.ListMemberNamesAsync(group.Id, cancellationToken);
        var shared = await groups.ListSharedDecksAsync(group.Id, userId, null, cancellationToken);
        return new GroupDto(
            group.Id,
            group.Name,
            role,
            role == GroupRole.Owner ? group.JoinCode : null,
            [.. group.Members
                .Select(m => new GroupMemberDto(m.UserId, names.GetValueOrDefault(m.UserId) ?? "Student", group.EnsureMember(m.UserId), m.JoinedAt))
                .OrderByDescending(m => m.Role)
                .ThenBy(m => m.JoinedAt)],
            [.. shared.OrderByDescending(d => d.SharedAt).Select(d => SharedDeckDto.From(d, userId))]);
    }
}
