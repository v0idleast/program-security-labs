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
    private readonly FakeEvents _events = new();
    private readonly FakeChallenges _challenges = new();
    private readonly InMemoryTwoFactors _twoFactors = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        var sessions = new SessionIssuer(new FakeIssuer(_clock), _tokens, new RefreshTokenSettings(TimeSpan.FromDays(7)), new TwoFactorSettings(), _clock);
        _service = new AuthService(
            _accounts, _tokens, sessions, _challenges, new SecondFactorVerifier(_twoFactors, _accounts, new PlainProtector(), _clock), new AuditTrail(_audit, _clock), _events, _clock);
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

        _audit.Entries.Should().HaveCount(2, "an unknown email is not recorded, only noted in the server log").And.OnlyContain(e => e.TargetId == account.Id && e.Action == AuditAction.SignIn);
        _audit.Entries.Select(e => (e.Outcome, e.ActorId)).Should().Equal((AuditOutcome.Success, account.Id), (AuditOutcome.Denied, null));
        _audit.Entries.Select(e => e.Details).Should().Equal(null, "Wrong password.");
        _events.Seen.Should().Equal("unknown");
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
        _events.Seen.Should().Equal($"reuse {login.User.Id}");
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

    [Fact]
    public async Task ARightPassword_IsOnlyHalfASignIn_WhenThereIsASecondFactor()
    {
        var (account, secret) = AddWithSecondFactor();

        var result = await _service.LoginAsync(new LoginRequest(account.Email, account.Password), default);

        result.Session.Should().BeNull();
        _tokens.Saved.Should().BeEmpty("no session may exist before the code");
        _audit.Entries.Should().BeEmpty();

        var session = await _service.LoginWithCodeAsync(new TwoFactorLoginRequest(result.Challenge!.ChallengeToken, CodeNow(secret)), default);
        session.User.Id.Should().Be(account.Id);
        session.User.TwoFactorEnabled.Should().BeTrue();
        _audit.Entries.Should().ContainSingle().Which.Details.Should().Be("With a one-time code.");
    }

    [Fact]
    public async Task ACode_WorksOnce_EvenWithinItsTime()
    {
        var (account, secret) = AddWithSecondFactor();
        var code = CodeNow(secret);
        await SignInWithCodeAsync(account, code);

        await FluentActions.Invoking(() => SignInWithCodeAsync(account, code)).Should().ThrowAsync<AuthenticationFailedException>().WithMessage("*already used*");

        _clock.UtcNow += TimeSpan.FromSeconds(Totp.StepSeconds);
        await SignInWithCodeAsync(account, CodeNow(secret));
        _tokens.Saved.Should().HaveCount(2);
    }

    [Fact]
    public async Task ARecoveryCode_WorksOnce_HoweverItIsTyped()
    {
        var (account, _) = AddWithSecondFactor("ABCDE-FGHJK", "KKKKK-22222");

        await SignInWithCodeAsync(account, " abcdefghjk ");

        _audit.Entries.Should().ContainSingle().Which.Details.Should().Be("With a recovery code.");
        await FluentActions.Invoking(() => SignInWithCodeAsync(account, "ABCDE-FGHJK")).Should().ThrowAsync<AuthenticationFailedException>();
        _twoFactors.Rows.Single().RecoveryCodeHashes.Should().ContainSingle("only the used one is gone");
    }

    [Fact]
    public async Task WrongCodes_LockTheAccount_AndTheRightPasswordDoesNotResetTheCount()
    {
        var (account, secret) = AddWithSecondFactor();
        for (var i = 0; i < 5; i++)
        {
            await FluentActions.Invoking(() => SignInWithCodeAsync(account, "000000")).Should().ThrowAsync<AuthenticationFailedException>();
        }

        account.LockedOut.Should().BeTrue();
        await FluentActions.Invoking(() => SignInWithCodeAsync(account, CodeNow(secret))).Should().ThrowAsync<AuthenticationFailedException>().WithMessage("*Too many*");
        _tokens.Saved.Should().BeEmpty();
    }

    [Fact]
    public async Task AChallenge_IsUselessAfterTheAccountChanged()
    {
        var (account, secret) = AddWithSecondFactor();
        var challenge = (await _service.LoginAsync(new LoginRequest(account.Email, account.Password), default)).Challenge!;

        account.Stamp = "stamp-2"; // e.g. the password was changed meanwhile
        var act = () => _service.LoginWithCodeAsync(new TwoFactorLoginRequest(challenge.ChallengeToken, CodeNow(secret)), default);
        await act.Should().ThrowAsync<AuthenticationFailedException>();

        account.Stamp = "stamp-1";
        account.IsBlocked = true;
        await act.Should().ThrowAsync<AccessDeniedException>();
        _tokens.Saved.Should().BeEmpty();
    }

    private (FakeAccount Account, byte[] Secret) AddWithSecondFactor(params string[] recoveryCodes)
    {
        var account = _accounts.Add("ann@uni.test", "secret123");
        account.HasSecondFactor = true;
        var secret = Totp.GenerateSecret();
        var twoFactor = TwoFactorAuth.Start(account.Id, Convert.ToHexString(secret));
        twoFactor.Enable(0, recoveryCodes.Select(RecoveryCode.Hash), _clock.UtcNow);
        _twoFactors.Rows.Add(twoFactor);
        return (account, secret);
    }

    private string CodeNow(byte[] secret) => Totp.CodeFor(secret, Totp.StepAt(_clock.UtcNow));

    private async Task<AuthResult> SignInWithCodeAsync(FakeAccount account, string code)
    {
        // In the lock the password step fails first; the challenge of an earlier sign-in must not help either.
        var challenge = _challenges.Issue(account.ToAccount());
        if (!account.LockedOut)
        {
            challenge = (await _service.LoginAsync(new LoginRequest(account.Email, account.Password), default)).Challenge!;
        }

        return await _service.LoginWithCodeAsync(new TwoFactorLoginRequest(challenge.ChallengeToken, code), default);
    }

    private async Task<AuthResult> LoginAsync()
    {
        _accounts.Add("ann@uni.test", "secret123");
        return (await _service.LoginAsync(new LoginRequest("ann@uni.test", "secret123"), default)).Session!;
    }

    private sealed class FakeEvents : ISecurityEvents
    {
        public List<string> Seen { get; } = [];

        public void SignInWithUnknownEmail() => Seen.Add("unknown");

        public void RefreshTokenReused(Guid userId) => Seen.Add($"reuse {userId}");
    }

    private sealed class PlainProtector : ISecretProtector
    {
        public string Protect(byte[] secret, Guid userId) => Convert.ToHexString(secret);

        public byte[]? Unprotect(string protectedSecret, Guid userId) => Convert.FromHexString(protectedSecret);
    }

    private sealed class FakeChallenges : ITwoFactorChallengeIssuer
    {
        public TwoFactorChallenge Issue(UserAccount account) => new($"{account.Id}|{account.SessionStamp}", DateTimeOffset.MaxValue);

        public Task<ChallengedAccount?> ReadAsync(string token) =>
            Task.FromResult<ChallengedAccount?>(new ChallengedAccount(Guid.Parse(token.Split('|')[0]), token.Split('|')[1]));
    }

    private sealed class InMemoryTwoFactors : ITwoFactorRepository
    {
        public List<TwoFactorAuth> Rows { get; } = [];

        public Task<TwoFactorAuth?> FindAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(Rows.SingleOrDefault(t => t.UserId == userId));

        public void Add(TwoFactorAuth twoFactor) => Rows.Add(twoFactor);

        public void Remove(TwoFactorAuth twoFactor) => Rows.Remove(twoFactor);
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
        public bool HasSecondFactor { get; set; }
        public int Failures { get; set; }

        public UserAccount ToAccount() => new(Id, Email, DisplayName, Role, IsBlocked, DateTimeOffset.UnixEpoch, Stamp, HasSecondFactor);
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

        public Task<CredentialCheckStatus> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<bool> IsLockedOutAsync(Guid userId, CancellationToken cancellationToken) => Task.FromResult(Get(userId).LockedOut);

        public Task<bool> CountFailureAsync(Guid userId, CancellationToken cancellationToken)
        {
            var account = Get(userId);
            account.LockedOut = ++account.Failures >= 5;
            return Task.FromResult(account.LockedOut);
        }

        public Task ResetFailuresAsync(Guid userId, CancellationToken cancellationToken)
        {
            Get(userId).Failures = 0;
            return Task.CompletedTask;
        }

        public Task SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<UserAccount> RenewSessionStampAsync(Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();

        private FakeAccount Get(Guid userId) => Accounts.Single(a => a.Id == userId);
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
