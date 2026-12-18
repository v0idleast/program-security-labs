using System.Net;
using System.Net.Http.Json;
using StudyForge.Api.Health;
using StudyForge.Api.IntegrationTests.Infrastructure;

namespace StudyForge.Api.IntegrationTests;

public sealed class HealthEndpointTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReportsHealthyWithDatabaseCheck()
    {
        var response = await _client.GetAsync("/api/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        body!.Status.Should().Be("Healthy");
        body.Checks.Should().ContainKey("database").WhoseValue.Should().Be("Healthy");
        body.Version.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task UnknownApiRoute_ReturnsProblemDetails404()
    {
        var response = await _client.GetAsync("/api/does-not-exist");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task SwaggerDocument_IsServedInDevelopment()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("StudyForge API");
    }
}
