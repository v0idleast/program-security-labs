using System.Net;
using System.Text.Json;
using StudyForge.Api.IntegrationTests.Infrastructure;

namespace StudyForge.Api.IntegrationTests.OpenApi;

/// <summary>The OpenAPI document is complete enough to be the API reference, and leaks nothing.</summary>
public sealed class OpenApiDocumentTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private static readonly string[] AnonymousOperations =
        ["POST /api/auth/register", "POST /api/auth/login", "POST /api/auth/login/two-factor", "POST /api/auth/refresh", "POST /api/auth/logout"];

    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    [Fact]
    public async Task EveryOperation_HasSummaryAndStatesWhoMayCallIt()
    {
        using var document = await LoadAsync();

        var operations = Operations(document).ToList();
        operations.Should().HaveCountGreaterThan(60);
        foreach (var (name, operation) in operations)
        {
            operation.TryGetProperty("summary", out var summary).Should().BeTrue($"{name} needs a summary");
            summary.GetString().Should().NotBeNullOrWhiteSpace(name);
            operation.GetProperty("description").GetString().Should().Contain("**Sign-in:**", name);

            var secured = operation.TryGetProperty("security", out var security) && security.GetArrayLength() > 0;
            if (AnonymousOperations.Contains(name))
            {
                secured.Should().BeFalse($"{name} is anonymous");
            }
            else
            {
                secured.Should().BeTrue($"{name} requires sign-in");
                operation.GetProperty("responses").TryGetProperty("401", out _).Should().BeTrue($"{name} documents 401");
            }
        }
    }

    [Fact]
    public async Task AdministrationOperations_RequireTheAdminRole()
    {
        using var document = await LoadAsync();

        var admin = Operations(document).Where(o => o.Name.Contains(" /api/admin/", StringComparison.Ordinal)).ToList();
        admin.Should().NotBeEmpty();
        foreach (var (name, operation) in admin)
        {
            operation.GetProperty("description").GetString().Should().Contain("role **Admin**", name);
            operation.GetProperty("responses").TryGetProperty("403", out _).Should().BeTrue($"{name} documents 403");
        }
    }

    [Fact]
    public async Task Schemas_AreDescribedFromXmlComments()
    {
        using var document = await LoadAsync();

        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject().ToList();
        var undocumented = schemas
            .Where(s => s.Name is not ("ProblemDetails" or "ValidationProblemDetails"))
            .Where(s => !s.Value.TryGetProperty("description", out var d) || string.IsNullOrWhiteSpace(d.GetString()))
            .Select(s => s.Name);
        undocumented.Should().BeEmpty();
    }

    [Fact]
    public async Task Document_ContainsNoSecretsOrLocalDetails()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/v1/swagger.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();

        text.Should().NotContain(StudyForgeApiFactory.AdminPassword)
            .And.NotContain(StudyForgeApiFactory.AdminEmail)
            .And.NotContain("Data Source", "the connection string is configuration")
            .And.NotContain(factory.StoragePath)
            .And.NotContain("/Users/")
            .And.NotContainEquivalentOf("api_key");
    }

    private async Task<JsonDocument> LoadAsync()
    {
        var json = await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        return JsonDocument.Parse(json);
    }

    private static IEnumerable<(string Name, JsonElement Operation)> Operations(JsonDocument document)
    {
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject().Where(m => Methods.Contains(m.Name)))
            {
                yield return ($"{method.Name.ToUpperInvariant()} {path.Name}", method.Value);
            }
        }
    }
}
