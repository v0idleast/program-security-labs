using StudyForge.Application.Auditing;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Groups;
using StudyForge.Application.Tests.Auditing;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Groups;

namespace StudyForge.Application.Tests.Groups;

public sealed class GroupServiceTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero)); // Tuesday
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryGroups _groups = new();
    private readonly InMemoryDecks _decks = new();
    private readonly GroupService _service;

    public GroupServiceTests() => _service = new GroupService(_groups, _decks, new AuditTrail(new InMemoryAuditLog(), _clock), _user, _clock);

    private StudyGroup GroupOf(Guid ownerId)
    {
        var group = StudyGroup.Create(ownerId, "Group", _clock.UtcNow);
        _groups.Add(group);
        return group;
    }

    [Fact]
    public async Task Join_AcceptsTheCodeAsTyped_AndHidesItFromTheNewMember()
    {
        var group = GroupOf(Guid.NewGuid());
        var typed = $" {group.JoinCode[..4].ToLowerInvariant()}-{group.JoinCode[4..]} ";

        var dto = await _service.JoinAsync(new JoinGroupRequest(typed), default);

        dto.Role.Should().Be(GroupRole.Member);
        dto.JoinCode.Should().BeNull();
        dto.Members.Select(m => m.Role).Should().Equal(GroupRole.Owner, GroupRole.Member);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("ABCD2345")]
    public async Task Join_WithAWrongCode_SaysTheSameForMalformedAndUnknownCodes(string code)
    {
        GroupOf(Guid.NewGuid());

        var act = () => _service.JoinAsync(new JoinGroupRequest(code), default);

        (await act.Should().ThrowAsync<DomainValidationException>()).WithMessage(GroupService.InvalidCodeMessage).Which.Field.Should().Be("code");
    }

    [Fact]
    public async Task Change_ThatMeetsAnotherOne_IsRepeatedOnFreshData()
    {
        var group = GroupOf(_user.Id);
        _groups.ConflictsLeft = 2;

        var dto = await _service.RenameAsync(group.Id, new SaveGroupRequest("Renamed"), default);

        dto.Name.Should().Be("Renamed");
        _groups.Loads.Should().Be(3);
    }

    [Fact]
    public async Task Change_ThatKeepsMeetingOthers_EndsAsConflict()
    {
        var group = GroupOf(_user.Id);
        _groups.ConflictsLeft = int.MaxValue;

        var act = () => _service.RenameAsync(group.Id, new SaveGroupRequest("Renamed"), default);

        await act.Should().ThrowAsync<ConflictException>();
        _groups.Loads.Should().Be(5);
    }

    [Fact]
    public async Task Share_ChecksMembershipAgain_WhenTheMemberWasRemovedMeanwhile()
    {
        var group = GroupOf(Guid.NewGuid());
        group.Join(_user.Id, _clock.UtcNow);
        var deck = Deck.Create(_user.Id, "Mine", null, null, _clock.UtcNow);
        _decks.Add(deck);
        _groups.ConflictsLeft = 1;
        _groups.OnConflict = () => group.RemoveMember(group.OwnerId, _user.Id, _clock.UtcNow);

        var act = () => _service.ShareDeckAsync(group.Id, new ShareDeckRequest(deck.Id), default);

        await act.Should().ThrowAsync<EntityNotFoundException>();
        group.SharedDecks.Should().BeEmpty();
    }

    [Fact]
    public async Task Leaderboard_CountsFromMonday_AndListsMembersWithoutReviews()
    {
        var group = GroupOf(_user.Id);
        var busy = Guid.NewGuid();
        group.Join(busy, _clock.UtcNow);
        DateOnly[] days = [new(2026, 12, 6), new(2026, 12, 7), new(2026, 12, 8)];
        _groups.Study.Add(new MemberStudyRow(busy, 12, days));

        var board = await _service.GetLeaderboardAsync(group.Id, default);

        board.WeekStart.Should().Be(new DateOnly(2026, 12, 7));
        _groups.AskedWeekStart.Should().Be(board.WeekStart);
        board.Entries.Select(e => (e.Rank, e.UserId, e.Reviews, e.Streak, e.IsMe)).Should().Equal((1, busy, 12, 3, false), (2, _user.Id, 0, 0, true));
    }

    private sealed class InMemoryGroups : InMemoryRepository<StudyGroup>, IGroupRepository
    {
        public int ConflictsLeft { get; set; }

        public Action OnConflict { get; set; } = () => { };

        public int Loads { get; private set; }

        public List<MemberStudyRow> Study { get; } = [];

        public DateOnly? AskedWeekStart { get; private set; }

        public Task<StudyGroup?> FindWithContentsAsync(Guid groupId, CancellationToken cancellationToken)
        {
            Loads++;
            return FindByIdAsync(groupId, cancellationToken);
        }

        public Task<StudyGroup?> FindByJoinCodeAsync(string joinCode, CancellationToken cancellationToken) =>
            Task.FromResult(Items.SingleOrDefault(g => g.JoinCode == joinCode));

        public Task<IReadOnlyList<GroupRow>> ListByMemberAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GroupRow>>([]);

        public Task<IReadOnlyDictionary<Guid, string>> ListMemberNamesAsync(Guid groupId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(Items.Single(g => g.Id == groupId).Members.ToDictionary(m => m.UserId, _ => "Name"));

        public Task<IReadOnlyList<SharedDeckRow>> ListSharedDecksAsync(Guid groupId, Guid viewerId, Guid? deckId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<SharedDeckRow>>([]);

        public Task<bool> IsSharedWithAsync(Guid deckId, Guid userId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<IReadOnlyList<MemberStudyRow>> ListStudyAsync(Guid groupId, DateOnly weekStart, CancellationToken cancellationToken)
        {
            AskedWeekStart = weekStart;
            return Task.FromResult<IReadOnlyList<MemberStudyRow>>(Study);
        }

        public override Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (ConflictsLeft <= 0)
            {
                return base.SaveChangesAsync(cancellationToken);
            }

            // The other request wins: what this one changed is thrown away together with its data.
            ConflictsLeft--;
            foreach (var group in Items)
            {
                foreach (var share in group.SharedDecks.ToList())
                {
                    group.UnshareDeck(share.DeckId, group.OwnerId, DateTimeOffset.UnixEpoch);
                }
            }

            OnConflict();
            throw new ConcurrentChangeException("Changed meanwhile.");
        }
    }
}
