using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.Controllers;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Domain.Users;

namespace StudyForge.Api.IntegrationTests.Admin;

/// <summary>Nobody but administrators gets into the administration.</summary>
public sealed class AdminAccessTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private const string SomeUser = "11111111-1111-1111-1111-111111111111";

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "users" },
        { "GET", $"users/{SomeUser}" },
        { "POST", $"users/{SomeUser}/block" },
        { "POST", $"users/{SomeUser}/unblock" },
        { "POST", $"users/{SomeUser}/two-factor/reset" },
        { "PUT", $"users/{SomeUser}/quota" },
        { "GET", "usage" },
        { "GET", "ai" },
        { "GET", "audit" },
    };

    private static HttpRequestMessage Request(string method, string path, string? token) => new(new HttpMethod(method), $"/api/admin/{path}")
    {
        Headers = { Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token) },
        Content = method == "PUT" ? JsonContent.Create(new { dailyAiQuota = 5 }) : null,
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task EveryEndpoint_IsForAdministratorsOnly(string method, string path)
    {
        var http = factory.CreateClient();
        var student = await StudentClient.RegisterAsync(factory);
        var admin = await StudentClient.AdminAsync(factory);

        (await http.SendAsync(Request(method, path, null))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await http.SendAsync(Request(method, path, "not-a-token"))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var refused = await http.SendAsync(Request(method, path, student.AccessToken));
        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        refused.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        (await http.SendAsync(Request(method, path, admin.AccessToken))).StatusCode
            .Should().Be(path.Contains(SomeUser) ? HttpStatusCode.NotFound : HttpStatusCode.OK);
    }

    [Fact]
    public void TheListAbove_HasEveryEndpoint_AndEachNeedsTheRole()
    {
        var actions = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase))
            .ToList();

        actions.Should().HaveCount(Endpoints.Count);
        actions.Should().OnlyContain(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Roles == UserRoles.Admin));
        actions.Should().OnlyContain(e => e.Metadata.GetMetadata<IAllowAnonymous>() == null);
    }

    [Fact]
    public async Task Registering_NeverGivesAnotherRole()
    {
        var http = factory.CreateClient();
        var body = new { email = AuthApi.UniqueEmail(), password = AuthApi.Password, displayName = "Sneaky", role = "Admin", roles = new[] { "Admin" }, isAdmin = true, dailyAiQuota = 999 };

        var auth = await (await http.PostAsJsonAsync("/api/auth/register", body)).ReadAuthAsync();

        auth.User.Role.Should().Be(UserRoles.Student);
        (await http.SendAsync(Request("GET", "users", auth.AccessToken))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ChangingAnAccount_CannotChangeItsRole()
    {
        var admin = await StudentClient.AdminAsync(factory);
        var student = await StudentClient.RegisterAsync(factory);

        await admin.PutAsync($"/api/admin/users/{student.UserId}/quota", new { dailyAiQuota = 5, role = "Admin", isBlocked = true }).OkAsync();

        (await admin.UserAsync(student.UserId)).Should().BeEquivalentTo(new { Role = "Student", IsBlocked = false, DailyAiQuota = 5 });
        (await student.Http.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AnEmailRegisteredBeforeTheAdministratorIsSeeded_StaysAnOrdinaryAccount()
    {
        var connection = $"Data Source=studyforge-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        using var first = new StudyForgeApiFactory(connection, null);
        var squatter = await StudentClient.RegisterAsync(first);

        using var restarted = new StudyForgeApiFactory(connection, null, new Dictionary<string, string> { ["SeedAdmin:Email"] = squatter.Email });
        var again = await StudentClient.SignInAsync(restarted, squatter.Email);

        (await again.Http.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        restarted.Logs.Lines.Should().Contain(l => l.Contains("not made an administrator"));
    }
}
