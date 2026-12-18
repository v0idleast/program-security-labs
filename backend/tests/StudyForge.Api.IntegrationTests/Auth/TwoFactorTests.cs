using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Admin;
using StudyForge.Application.Auth;
using StudyForge.Domain.Users;
using StudyForge.Infrastructure.Encryption;
using StudyForge.Infrastructure.Identity;
using StudyForge.Infrastructure.Persistence;
using StudyForge.Infrastructure.Storage;

namespace StudyForge.Api.IntegrationTests.Auth;

/// <summary>Two-factor sign-in and password change through the real server, with a clock the test moves.</summary>
public sealed class TwoFactorTests : IDisposable
{
    private const string NewPassword = "another-horse-8";

    private readonly MutableClock _clock = new();
    private readonly StudyForgeApiFactory _factory;
    private readonly WebApplicationFactory<Program> _app;

    public TwoFactorTests()
    {
        _factory = new StudyForgeApiFactory(
            $"Data Source=studyforge-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared", null, new Dictionary<string, string> { ["TwoFactor:RequiredForAdmins"] = "true" });
        _app = _factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IClock>(_clock)));
    }

    public void Dispose()
    {
        _app.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task WithASecondFactor_ThePasswordAloneOpensNothing()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, enabled) = await TurnOnAsync(student);
        var http = _app.CreateClient();

        var password = await http.LoginAsync(student.Email);
        password.StatusCode.Should().Be(HttpStatusCode.Accepted);
        password.Headers.Contains("Set-Cookie").Should().BeFalse();
        var challenge = (await password.Content.ReadFromJsonAsync<TwoFactorChallenge>())!;
        (await http.MeAsync(challenge.ChallengeToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, "a challenge is not an access token");

        (await CodeAsync(http, challenge, "000000")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await CodeAsync(http, challenge with { ChallengeToken = enabled.Session.AccessToken }, Code(secret))).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized, "an access token is not a challenge");

        var session = await CodeAsync(http, challenge, Code(secret));
        session.StatusCode.Should().Be(HttpStatusCode.OK);
        session.RefreshCookieValue().Should().NotBeEmpty();
        (await http.MeAsync((await session.ReadAuthAsync()).AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AChallenge_LastsFiveMinutes()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, _) = await TurnOnAsync(student);
        var http = _app.CreateClient();
        var challenge = (await (await http.LoginAsync(student.Email)).Content.ReadFromJsonAsync<TwoFactorChallenge>())!;

        _clock.Advance(TimeSpan.FromMinutes(5));

        (await CodeAsync(http, challenge, Code(secret))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TurningItOn_EndsOtherSessions_AndStoresNothingReadable()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var elsewhere = await StudentClient.SignInAsync(_app, student.Email);

        var (secret, enabled) = await TurnOnAsync(student);

        enabled.RecoveryCodes.Should().HaveCount(10);
        (await elsewhere.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _app.CreateClient().RefreshAsync(elsewhere.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _app.CreateClient().MeAsync(enabled.Session.AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var scope = _app.Services.CreateAsyncScope();
        var row = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>().TwoFactorAuths.Single();
        row.ProtectedSecret.Should().NotContain(Totp.ToBase32(secret)).And.NotContain(Convert.ToBase64String(secret));
        row.RecoveryCodeHashes.Should().HaveCount(10).And.NotIntersectWith(enabled.RecoveryCodes);
        _factory.Logs.Lines.Should().NotContain(l => l.Contains(Totp.ToBase32(secret)));
    }

    [Fact]
    public async Task TheSameCodeTwiceAtOnce_GivesOneSession()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, _) = await TurnOnAsync(student);
        var http = _app.CreateClient();
        var challenge = (await (await http.LoginAsync(student.Email)).Content.ReadFromJsonAsync<TwoFactorChallenge>())!;
        var code = Code(secret);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CodeAsync(_app.CreateClient(), challenge, code)));

        answers.Count(a => a.StatusCode == HttpStatusCode.OK).Should().Be(1);
        answers.Where(a => a.StatusCode != HttpStatusCode.OK).Should().OnlyContain(a => a.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FiveWrongCodes_LockTheAccount_EvenWithTheRightPasswordInBetween()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, _) = await TurnOnAsync(student);
        var http = _app.CreateClient();
        for (var i = 0; i < 5; i++)
        {
            var challenge = (await (await http.LoginAsync(student.Email)).Content.ReadFromJsonAsync<TwoFactorChallenge>())!;
            await CodeAsync(http, challenge, "wrong");
        }

        var locked = await http.LoginAsync(student.Email);

        locked.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await locked.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Contain("Too many");
    }

    [Fact]
    public async Task TheAdministration_OpensOnlyAfterASecondFactor()
    {
        var admin = await StudentClient.AdminAsync(_app);
        (await admin.GetAsync<UserDto>("/api/auth/me"))!.MustSetUpTwoFactor.Should().BeTrue();

        var refused = await admin.Http.GetAsync("/api/admin/users");
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await refused.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Contain("two-factor");

        var (secret, enabled) = await TurnOnAsync(admin, StudyForgeApiFactory.AdminPassword);
        admin.Http.DefaultRequestHeaders.Authorization = new("Bearer", enabled.Session.AccessToken);
        (await admin.Http.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.OK);

        _clock.Advance(TimeSpan.FromMinutes(1));
        (await admin.PostAsync("/api/auth/two-factor/disable", new ConfirmTwoFactorRequest(StudyForgeApiFactory.AdminPassword, Code(secret)))).StatusCode
            .Should().Be(HttpStatusCode.Conflict, "an administrator cannot go back to one factor");
    }

    [Fact]
    public async Task AStudent_TurnsItOffWithBothFactorsOnly()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, enabled) = await TurnOnAsync(student);
        student.Http.DefaultRequestHeaders.Authorization = new("Bearer", enabled.Session.AccessToken);
        _clock.Advance(TimeSpan.FromMinutes(1));

        (await student.PostAsync("/api/auth/two-factor/disable", new ConfirmTwoFactorRequest("wrong-password-1", Code(secret)))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsync("/api/auth/two-factor/disable", new ConfirmTwoFactorRequest(AuthApi.Password, "000000"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsync("/api/auth/two-factor/disable", new ConfirmTwoFactorRequest(AuthApi.Password, Code(secret)))).StatusCode.Should().Be(HttpStatusCode.OK);

        (await _app.CreateClient().LoginAsync(student.Email)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NewRecoveryCodes_ReplaceTheOldOnes()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (secret, enabled) = await TurnOnAsync(student);
        student.Http.DefaultRequestHeaders.Authorization = new("Bearer", enabled.Session.AccessToken);
        _clock.Advance(TimeSpan.FromMinutes(1));

        var renewed = await student.PostAsync("/api/auth/two-factor/recovery-codes", new ConfirmTwoFactorRequest(AuthApi.Password, Code(secret)));
        var codes = (await renewed.Content.ReadFromJsonAsync<RecoveryCodesResponse>())!.RecoveryCodes;

        var http = _app.CreateClient();
        var challenge = (await (await http.LoginAsync(student.Email)).Content.ReadFromJsonAsync<TwoFactorChallenge>())!;
        (await CodeAsync(http, challenge, enabled.RecoveryCodes[0])).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await CodeAsync(http, challenge, codes[0])).StatusCode.Should().Be(HttpStatusCode.OK);
        (await student.GetAsync<TwoFactorStatusDto>("/api/auth/two-factor"))!.RecoveryCodesLeft.Should().Be(9);
    }

    [Fact]
    public async Task AnAdministrator_HelpsSomebodyWhoLostEverything_ButNotThemselves()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var (_, enabled) = await TurnOnAsync(student);
        var admin = await StudentClient.AdminAsync(_app);
        var (_, adminEnabled) = await TurnOnAsync(admin, StudyForgeApiFactory.AdminPassword);
        admin.Http.DefaultRequestHeaders.Authorization = new("Bearer", adminEnabled.Session.AccessToken);

        var reset = await admin.PostAsync($"/api/admin/users/{student.UserId}/two-factor/reset");

        (await reset.ReadAsync<AdminUserDto>())!.TwoFactorEnabled.Should().BeFalse();
        (await _app.CreateClient().MeAsync(enabled.Session.AccessToken)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _app.CreateClient().LoginAsync(student.Email)).StatusCode.Should().Be(HttpStatusCode.OK, "the password is still needed");
        (await admin.PostAsync($"/api/admin/users/{admin.UserId}/two-factor/reset")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.Http.GetStringAsync("/api/admin/audit?action=ResetTwoFactor")).Should().Contain(student.UserId.ToString()).And.Contain("Success").And.Contain("Denied");
    }

    [Fact]
    public async Task ChangingThePassword_EndsOtherSessions_AndNeedsTheOldOne()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var elsewhere = await StudentClient.SignInAsync(_app, student.Email);

        (await student.PostAsync("/api/auth/password", new ChangePasswordRequest("wrong-password-1", NewPassword))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await student.PostAsync("/api/auth/password", new ChangePasswordRequest(AuthApi.Password, AuthApi.Password))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var changed = await student.PostAsync("/api/auth/password", new ChangePasswordRequest(AuthApi.Password, NewPassword));

        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        var http = _app.CreateClient();
        (await http.MeAsync((await changed.ReadAuthAsync()).AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await elsewhere.Http.GetAsync("/api/decks")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await http.RefreshAsync(elsewhere.RefreshCookie)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await http.LoginAsync(student.Email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await http.LoginAsync(student.Email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("Password123")]
    [InlineData("qwerty123")]
    public async Task FrequentPasswords_AreRefused(string password)
    {
        var http = _app.CreateClient();
        var problem = await (await http.RegisterAsync(AuthApi.UniqueEmail(), password)).Content.ReadFromJsonAsync<ValidationProblemDetails>();
        problem!.Errors["password"].Should().ContainMatch("*many people*");

        var student = await StudentClient.RegisterAsync(_app);
        var change = await student.PostAsync("/api/auth/password", new ChangePasswordRequest(AuthApi.Password, password));
        (await change.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("newPassword");
    }

    [Fact]
    public async Task APasswordWithTheNameFromTheEmail_IsRefused() =>
        (await _app.CreateClient().RegisterAsync("olenka@uni.test", "Olenka-2026")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task AfterReplacingTheMasterKey_CodesAndUploadsStillWork()
    {
        var student = await StudentClient.RegisterAsync(_app);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "notes.txt", Encoding.UTF8.GetBytes("# Cells\n\nOsmosis is the diffusion of water through a membrane."));
        var (secret, _) = await TurnOnAsync(student);

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<KeyRotation>().RotateAsync(default)).Should().Be((2, 1, 1));
            var stored = await scope.ServiceProvider.GetRequiredService<LocalFileStorage>().ReadAllAsync($"{student.UserId:N}/{document.Id:N}.txt", default);
            DataCipher.KeyVersionOf(stored).Should().Be(2);
            stored.AsSpan().IndexOf("Osmosis"u8).Should().Be(-1);
        }

        var http = _app.CreateClient();
        var challenge = (await (await http.LoginAsync(student.Email)).Content.ReadFromJsonAsync<TwoFactorChallenge>())!;
        (await CodeAsync(http, challenge, Code(secret))).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Passwords_AreHashedWithTheConfiguredRounds_AndOlderHashesAreReplacedAtSignIn()
    {
        var student = await StudentClient.RegisterAsync(_app);
        (await HashAsync(student.UserId)).Should().Match<(int Prf, int Rounds)>(h => h.Prf == 2 && h.Rounds == 220_000);

        await HashAsync(student.UserId, new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser(), AuthApi.Password));
        (await HashAsync(student.UserId)).Rounds.Should().Be(100_000);

        (await _app.CreateClient().LoginAsync(student.Email)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await HashAsync(student.UserId)).Rounds.Should().Be(220_000);
    }

    /// <summary>Reads algorithm (2 = HMAC-SHA512) and rounds from the header of the stored hash, after replacing it when one is given.</summary>
    private async Task<(int Prf, int Rounds)> HashAsync(Guid userId, string? replacement = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
        var user = db.Users.Single(u => u.Id == userId);
        user.PasswordHash = replacement ?? user.PasswordHash;
        await db.SaveChangesAsync();
        var bytes = Convert.FromBase64String(user.PasswordHash!);
        return (BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(1)), BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(5)));
    }

    private string Code(byte[] secret) => Totp.CodeFor(secret, Totp.StepAt(_clock.UtcNow));

    private static Task<HttpResponseMessage> CodeAsync(HttpClient http, TwoFactorChallenge challenge, string code) =>
        http.PostAsJsonAsync("/api/auth/login/two-factor", new TwoFactorLoginRequest(challenge.ChallengeToken, code));

    /// <summary>Does what the person does with the app, and moves the clock to the next code.</summary>
    private async Task<(byte[] Secret, TwoFactorEnabledResponse Enabled)> TurnOnAsync(StudentClient user, string password = AuthApi.Password)
    {
        var setup = (await (await user.PostAsync("/api/auth/two-factor/setup", new ConfirmPasswordRequest(password))).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<TwoFactorSetupDto>())!;
        setup.Uri.Should().StartWith("otpauth://totp/StudyForge:").And.Contain($"secret={setup.Secret}&");
        var secret = FromBase32(setup.Secret);
        (await user.PostAsync("/api/auth/two-factor/enable", new EnableTwoFactorRequest("000000"))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var enabled = await user.PostAsync("/api/auth/two-factor/enable", new EnableTwoFactorRequest(Code(secret)));
        enabled.EnsureSuccessStatusCode();
        _clock.Advance(TimeSpan.FromSeconds(Totp.StepSeconds));
        return (secret, (await enabled.Content.ReadFromJsonAsync<TwoFactorEnabledResponse>())!);
    }

    private static byte[] FromBase32(string text)
    {
        var bits = string.Concat(text.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c), 2).PadLeft(5, '0')));
        return [.. Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2))];
    }
}
