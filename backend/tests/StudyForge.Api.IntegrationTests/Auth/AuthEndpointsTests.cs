using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using StudyForge.Api.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Auth;
using StudyForge.Domain.Users;

namespace StudyForge.Api.IntegrationTests.Auth;

public sealed class AuthEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    [Fact]
    public async Task Register_CreatesStudent_ReturnsAccessToken_AndSetsHardenedRefreshCookie()
    {
        var email = AuthApi.UniqueEmail();

        var response = await _client.RegisterAsync(email);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.ReadAuthAsync();
        body.User.Email.Should().Be(email);
        body.User.Role.Should().Be(UserRoles.Student);
        body.AccessToken.Should().NotBeNullOrWhiteSpace();
        body.AccessTokenExpiresAt.Should().BeAfter(DateTimeOffset.UtcNow);

        var cookie = response.RefreshSetCookie().ToLowerInvariant();
        cookie.Should().Contain("httponly").And.Contain("samesite=strict").And.Contain("path=/api/auth");
        (await response.Content.ReadAsStringAsync()).Should().NotContain(response.RefreshCookieValue(),
            "the refresh token must only travel in the HTTP-only cookie");
    }

    [Fact]
    public async Task Register_WithExistingEmailInAnyCase_Returns409()
    {
        var email = AuthApi.UniqueEmail();
        await _client.RegisterAsync(email);

        var response = await _client.RegisterAsync(email.ToUpperInvariant());

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Theory]
    [InlineData("not-an-email", AuthApi.Password, "Ann", "Email")]
    [InlineData("ann@uni.test", "short1", "Ann", "Password")]
    [InlineData("ann@uni.test", "onlyletters", "Ann", "Password")]
    [InlineData("ann@uni.test", "1234567890", "Ann", "Password")]
    [InlineData("ann@uni.test", AuthApi.Password, "A", "DisplayName")]
    public async Task Register_WithInvalidInput_Returns400WithFieldErrors(string email, string password, string displayName, string field)
    {
        var response = await _client.RegisterAsync(email, password, displayName);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        problem!.Errors.Keys.Should().Contain(key => key.Equals(field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsTokenAcceptedByMe()
    {
        var email = AuthApi.UniqueEmail();
        await _client.RegisterAsync(email, displayName: "Ann Smith");

        var login = await _client.LoginAsync(email);
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var me = await _client.MeAsync((await login.ReadAuthAsync()).AccessToken);
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await me.Content.ReadAsStringAsync();
        json.Should().NotContainEquivalentOf("password").And.NotContainEquivalentOf("securityStamp");
        var user = await me.Content.ReadFromJsonAsync<UserDto>();
        user!.Email.Should().Be(email);
        user.DisplayName.Should().Be("Ann Smith");
    }

    [Fact]
    public async Task Login_WithWrongPasswordOrUnknownEmail_Returns401WithSameMessage()
    {
        var email = AuthApi.UniqueEmail();
        await _client.RegisterAsync(email);

        var wrongPassword = await _client.LoginAsync(email, "wrong-password-1");
        var unknownEmail = await _client.LoginAsync(AuthApi.UniqueEmail());

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var a = await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>();
        var b = await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>();
        a!.Detail.Should().Be(b!.Detail).And.Be("Invalid email or password.");
    }

    [Fact]
    public async Task Login_AfterFiveFailures_LocksTheAccountEvenForTheRightPassword()
    {
        var email = AuthApi.UniqueEmail();
        await _client.RegisterAsync(email);

        for (var i = 0; i < 5; i++)
        {
            await _client.LoginAsync(email, "wrong-password-1");
        }

        var response = await _client.LoginAsync(email);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail.Should().Contain("Too many");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-jwt")]
    public async Task Me_WithoutValidToken_Returns401(string? token)
    {
        var response = await _client.MeAsync(token);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_WithTamperedToken_Returns401()
    {
        var token = (await (await _client.RegisterAsync(AuthApi.UniqueEmail())).ReadAuthAsync()).AccessToken;
        var parts = token.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}.{(parts[2][0] == 'A' ? 'B' : 'A')}{parts[2][1..]}";

        var response = await _client.MeAsync(tampered);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_RotatesCookie_AndReuseOfOldCookieRevokesTheSession()
    {
        var clock = new MutableClock();
        using var app = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IClock>(clock)));
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var register = await client.RegisterAsync(AuthApi.UniqueEmail());
        var firstCookie = register.RefreshCookieValue();

        var refresh = await client.RefreshAsync(firstCookie);
        refresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondCookie = refresh.RefreshCookieValue();
        secondCookie.Should().NotBe(firstCookie);
        (await client.MeAsync((await refresh.ReadAuthAsync()).AccessToken)).StatusCode.Should().Be(HttpStatusCode.OK);

        clock.Advance(TimeSpan.FromMinutes(1));
        var reuse = await client.RefreshAsync(firstCookie);
        reuse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var afterTheft = await client.RefreshAsync(secondCookie);
        afterTheft.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "reusing a rotated token revokes the whole session");
    }

    [Fact]
    public async Task Refresh_ParallelRequestsWithTheSameCookie_KeepTheWinnersSession()
    {
        var firstCookie = (await _client.RegisterAsync(AuthApi.UniqueEmail())).RefreshCookieValue();
        var winner = await _client.RefreshAsync(firstCookie);

        var loser = await _client.RefreshAsync(firstCookie);

        loser.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        loser.Headers.Contains("Set-Cookie").Should().BeFalse("the browser must keep the winner's new cookie");
        (await _client.RefreshAsync(winner.RefreshCookieValue())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_Returns401()
    {
        var response = await _client.RefreshAsync(null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesRefreshTokenAndClearsCookie()
    {
        var cookie = (await _client.RegisterAsync(AuthApi.UniqueEmail())).RefreshCookieValue();

        var logout = await _client.LogoutAsync(cookie);

        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        logout.RefreshSetCookie().Should().Contain("expires=Thu, 01 Jan 1970");
        (await _client.RefreshAsync(cookie)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SeededAdmin_CanSignInWithAdminRole()
    {
        var response = await _client.LoginAsync(StudyForgeApiFactory.AdminEmail, StudyForgeApiFactory.AdminPassword);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.ReadAuthAsync()).User.Role.Should().Be(UserRoles.Admin);
    }

    [Fact]
    public async Task CredentialEndpoints_AreRateLimited()
    {
        using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:CredentialsPerMinute", "2"));
        var client = limited.CreateClient();

        await client.LoginAsync(AuthApi.UniqueEmail());
        await client.LoginAsync(AuthApi.UniqueEmail());
        var third = await client.LoginAsync(AuthApi.UniqueEmail());

        third.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }
}
