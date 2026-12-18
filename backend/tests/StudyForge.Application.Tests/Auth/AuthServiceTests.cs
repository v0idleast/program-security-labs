using StudyForge.Application.Abstractions;
using StudyForge.Application.Auditing;
using StudyForge.Application.Auth;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Tests.Auditing;
using StudyForge.Domain.Auditing;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Users;

namespace StudyForge.Application.Tests.Auth;

public sealed class AuthServiceTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeAccountStore _accounts = new();
    private readonly InMemoryRefreshTokens _tokens = new();
    private readonly InMemoryAuditLog _audit = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _service = new AuthService(_accounts, new FakeIssuer(_clock), _tokens, new RefreshTokenSettings(TimeSpan.FromDays(7)), new AuditTrail(_audit, _clock), _clock);
    }

    [Fact]
    public async Task Register_CreatesStudentWithTrimmedInputAndIssuesTokens()
    {
        var result = await _service.RegisterAsync(new RegisterRequest("  ann@uni.test ", "secret123", "  Ann "), default);

        result.User.Email.Should().Be("ann@uni.test");
        result.User.DisplayName.Should().Be("Ann");
        result.User.Role.Should().Be(UserRoles.Student);
        result.AccessToken.Token.Should().Be($"access-for-{result.User.Id}");
        result.RefreshTokenExpiresAt.Should().Be(_clock.UtcNow.AddDays(7));
        _tokens.Saved.Should().ContainSingle()
            .Which.TokenHash.Should().Be(RefreshTokenSecret.Hash(result.RefreshToken), "only the hash is stored");
    }

    [Fact]
    public async Task Login_WithWrongPassword_FailsWithGenericMessage()
    {
        _accounts.Add("ann@uni.test", "secret123");

        var act = () => _service.LoginAsync(new LoginRequest("ann@uni.test", "wrong"), default);

        (await act.Should().ThrowAsync<AuthenticationFailedException>())
            .WithMessage(AuthenticationFailedException.InvalidCredentialsMessage);
    }

    [Fact]
    public async Task Login_WhenLockedOut_FailsWithLockoutMessage()
    {
        _accounts.Add("ann@uni.test", "secret123").LockedOut = true;

        var act = () => _service.LoginAsync(new LoginRequest("ann@uni.test", "secret123"), default);

        (await act.Should().ThrowAsync<AuthenticationFailedException>()).WithMessage("*Too many*");
    }

    [Fact]
    public async Task Login_WhenBlocked_IsDenied()
    {
        _accounts.Add("ann@uni.test", "secret123").IsBlocked = true;

        var act = () => _service.LoginAsync(new LoginRequest("ann@uni.test", "secret123"), default);

        await act.Should().ThrowAsync<AccessDeniedException>();
        _tokens.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task SignIns_AreAudited_ButNotTypedTexts()
    {
        var account = _accounts.Add("ann@uni.test", "secret123");

        await _service.LoginAsync(new LoginRequest("ann@uni.test", "secret123"), default);
        await _service.Invoking(s => s.LoginAsync(new LoginRequest("ann@uni.test", "wrong-secret"), default)).Should().ThrowAsync<AuthenticationFailedException>();
        await _service.Invoking(s => s.LoginAsync(new LoginRequest("my-password-by-mistake", "x"), default)).Should().ThrowAsync<AuthenticationFailedException>();

        _audit.Entries.Should().HaveCount(2, "an unknown email is not recorded").And.OnlyContain(e => e.TargetId == account.Id && e.Action == AuditAction.SignIn);
        _audit.Entries.Select(e => (e.Outcome, e.ActorId)).Should().Equal((AuditOutcome.Success, account.Id), (AuditOutcome.Denied, null));
        _audit.Entries.Select(e => e.Details).Should().Equal(null, "Wrong password.");
    }

    [Fact]
    public async Task BlockedAndLockedSignIns_AreAuditedWithTheReason()
    {
        _accounts.Add("b@uni.test", "secret123").IsBlocked = true;
        _accounts.Add("l@uni.test", "secret123").LockedOut = true;

        await _service.Invoking(s => s.LoginAsync(new LoginRequest("b@uni.test", "secret123"), default)).Should().ThrowAsync<AccessDeniedException>();
        await _service.Invoking(s => s.LoginAsync(new LoginRequest("l@uni.test", "secret123"), default)).Should().ThrowAsync<AuthenticationFailedException>();

        _audit.Entries.Select(e => e.Details).Should().Equal("The account is blocked.", "Too many failed attempts.");
        _audit.Entries.Should().OnlyContain(e => e.Outcome == AuditOutcome.Denied);
    }

    [Fact]
    public async Task AnAccessToken_IsValidOnlyForTheStampAndRoleTheAccountHasNow()
    {
        var account = _accounts.Add("ann@uni.test", "secret123");
        Task<bool> Valid(string? stamp, string? role) => _service.IsSessionValidAsync(account.Id, stamp, role, default);

        (await Valid("stamp-1", UserRoles.Student)).Should().BeTrue();
        (await Valid("stamp-0", UserRoles.Student)).Should().BeFalse();
        (await Valid(null, UserRoles.Student)).Should().BeFalse("tokens from before the check carry no stamp");
        (await Valid("stamp-1", UserRoles.Admin)).Should().BeFalse();
        (await _service.IsSessionValidAsync(Guid.NewGuid(), "stamp-1", UserRoles.Student, default)).Should().BeFalse();

        account.IsBlocked = true;
        (await Valid("stamp-1", UserRoles.Student)).Should().BeFalse();
    }

    [Fact]
    public async Task Refresh_RotatesTheToken()
    {
        var login = await LoginAsync();

        var refreshed = await _service.RefreshAsync(login.RefreshToken, default);

        refreshed.RefreshToken.Should().NotBe(login.RefreshToken);
        var old = _tokens.Saved.Single(t => t.TokenHash == RefreshTokenSecret.Hash(login.RefreshToken));
        old.IsRevoked.Should().BeTrue();
        old.ReplacedByTokenId.Should().Be(_tokens.Saved.Single(t => t.TokenHash == RefreshTokenSecret.Hash(refreshed.RefreshToken)).Id);
    }

    [Fact]
    public async Task Refresh_WithReusedToken_RevokesEverySessionOfTheUser()
    {
        var login = await LoginAsync();
        var refreshed = await _service.RefreshAsync(login.RefreshToken, default);
        _clock.UtcNow += AuthService.RotationGracePeriod;

        var reuse = () => _service.RefreshAsync(login.RefreshToken, default);

        await reuse.Should().ThrowAsync<AuthenticationFailedException>();
        _tokens.Saved.Should().OnlyContain(t => t.IsRevoked);
        await FluentActions.Invoking(() => _service.RefreshAsync(refreshed.RefreshToken, default))
            .Should().ThrowAsync<AuthenticationFailedException>();
    }

    [Fact]
    public async Task Refresh_WithJustRotatedToken_IsRejectedButKeepsTheNewSession()
    {
        var login = await LoginAsync();
        var refreshed = await _service.RefreshAsync(login.RefreshToken, default);
        _clock.UtcNow += TimeSpan.FromSeconds(5);

        await FluentActions.Invoking(() => _service.RefreshAsync(login.RefreshToken, default))
            .Should().ThrowAsync<AuthenticationFailedException>();

        (await _service.RefreshAsync(refreshed.RefreshToken, default)).User.Id.Should().Be(login.User.Id);
    }

    [Fact]
    public async Task Refresh_WithExpiredToken_Fails()
    {
        var login = await LoginAsync();
        _clock.UtcNow = _clock.UtcNow.AddDays(8);

        var act = () => _service.RefreshAsync(login.RefreshToken, default);

        await act.Should().ThrowAsync<AuthenticationFailedException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-known-token")]
    public async Task Refresh_WithMissingOrUnknownToken_Fails(string? token)
    {
        var act = () => _service.RefreshAsync(token, default);

        await act.Should().ThrowAsync<AuthenticationFailedException>();
    }

    [Fact]
    public async Task Refresh_ForBlockedUser_IsDeniedAndRevokesSessions()
    {
        var login = await LoginAsync();
        _accounts.Accounts.Single().IsBlocked = true;

        var act = () => _service.RefreshAsync(login.RefreshToken, default);

        await act.Should().ThrowAsync<AccessDeniedException>();
        _tokens.Saved.Should().OnlyContain(t => t.IsRevoked);
    }

    [Fact]
    public async Task Logout_RevokesTokenAndIgnoresRepeatedOrUnknownTokens()
    {
        var login = await LoginAsync();

        await _service.LogoutAsync(login.RefreshToken, default);
        await _service.LogoutAsync(login.RefreshToken, default);
        await _service.LogoutAsync(null, default);

        _tokens.Saved.Single().IsRevoked.Should().BeTrue();
        await FluentActions.Invoking(() => _service.RefreshAsync(login.RefreshToken, default))
            .Should().ThrowAsync<AuthenticationFailedException>();
    }

    [Fact]
    public async Task GetProfile_ReturnsUserOrThrowsNotFound()
    {
        var login = await LoginAsync();

        (await _service.GetProfileAsync(login.User.Id, default)).Should().Be(login.User);
        await FluentActions.Invoking(() => _service.GetProfileAsync(Guid.NewGuid(), default))
            .Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public void RefreshTokenSecret_IsRandomUrlSafeAndHashedDeterministically()
    {
        var a = RefreshTokenSecret.Generate();
        var b = RefreshTokenSecret.Generate();

        a.Should().NotBe(b).And.MatchRegex("^[A-Za-z0-9_-]{43}$");
        RefreshTokenSecret.Hash(a).Should().Be(RefreshTokenSecret.Hash(a)).And.HaveLength(64).And.NotBe(RefreshTokenSecret.Hash(b));
    }

    private Task<AuthResult> LoginAsync()
    {
        _accounts.Add("ann@uni.test", "secret123");
        return _service.LoginAsync(new LoginRequest("ann@uni.test", "secret123"), default);
    }

    private sealed class FakeClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private sealed class FakeIssuer(IClock clock) : IAccessTokenIssuer
    {
        public AccessToken Issue(UserAccount account) => new($"access-for-{account.Id}", clock.UtcNow.AddMinutes(15));
    }

    private sealed class FakeAccount
    {
        public Guid Id { get; } = Guid.NewGuid();
        public required string Email { get; init; }
        public required string Password { get; init; }
        public string DisplayName { get; init; } = "Ann";
        public string Role { get; init; } = UserRoles.Student;
        public bool IsBlocked { get; set; }
        public bool LockedOut { get; set; }
        public string Stamp { get; set; } = "stamp-1";

        public UserAccount ToAccount() => new(Id, Email, DisplayName, Role, IsBlocked, DateTimeOffset.UnixEpoch, Stamp);
    }

    private sealed class FakeAccountStore : IUserAccountStore
    {
        public List<FakeAccount> Accounts { get; } = [];

        public FakeAccount Add(string email, string password)
        {
            var account = new FakeAccount { Email = email, Password = password };
            Accounts.Add(account);
            return account;
        }

        public Task<UserAccount> CreateAsync(string email, string password, string displayName, string role, CancellationToken cancellationToken)
        {
            var account = new FakeAccount { Email = email, Password = password, DisplayName = displayName, Role = role };
            Accounts.Add(account);
            return Task.FromResult(account.ToAccount());
        }

        public Task<CredentialCheckResult> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken)
        {
            var account = Accounts.SingleOrDefault(a => a.Email == email);
            var result = account switch
            {
                null => new CredentialCheckResult(CredentialCheckStatus.InvalidCredentials, null),
                { LockedOut: true } => new CredentialCheckResult(CredentialCheckStatus.LockedOut, account.ToAccount()),
                _ when account.Password != password => new CredentialCheckResult(CredentialCheckStatus.InvalidCredentials, account.ToAccount()),
                _ => new CredentialCheckResult(CredentialCheckStatus.Succeeded, account.ToAccount()),
            };
            return Task.FromResult(result);
        }

        public Task<UserAccount?> FindByIdAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.SingleOrDefault(a => a.Id == userId)?.ToAccount());

        public Task<UserSession?> FindSessionAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Accounts.SingleOrDefault(a => a.Id == userId) is { } a ? new UserSession(a.Stamp, a.Role, a.IsBlocked) : null);
    }

    private sealed class InMemoryRefreshTokens : IRefreshTokenRepository
    {
        private readonly List<RefreshToken> _pending = [];

        public List<RefreshToken> Saved { get; } = [];

        /// <summary>Another request that gets in before the next save, which then fails.</summary>
        public Action? BeforeNextSave { get; set; }

        public Task<RefreshToken?> ReloadAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Saved.SingleOrDefault(t => t.Id == id));

        public void Add(RefreshToken token) => _pending.Add(token);

        public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
            Task.FromResult(Saved.SingleOrDefault(t => t.TokenHash == tokenHash));

        public Task<IReadOnlyList<RefreshToken>> ListUnrevokedForUserAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RefreshToken>>(Saved.Where(t => t.UserId == userId && !t.IsRevoked).ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (BeforeNextSave is { } other)
            {
                BeforeNextSave = null;
                _pending.Clear();
                other();
                throw new ConcurrentChangeException("changed");
            }

            Saved.AddRange(_pending);
            _pending.Clear();
            return Task.CompletedTask;
        }
    }
}
