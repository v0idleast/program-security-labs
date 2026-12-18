using System.Net;
using System.Text.Json;
using StudyForge.Api.IntegrationTests.Auth;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Api.Logging;

namespace StudyForge.Api.IntegrationTests.Monitoring;

/// <summary>The log files of the real server.</summary>
public sealed class LoggingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("studyforge-logs-").FullName;
    private readonly StudyForgeApiFactory _factory;

    public LoggingTests() => _factory = new StudyForgeApiFactory(
        $"Data Source=studyforge-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared", null, new Dictionary<string, string> { ["FileLog:Folder"] = _folder });

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task ARequest_CanBeFoundByItsId_WithUserAddressAndResult()
    {
        var student = await StudentClient.RegisterAsync(_factory);

        var response = await student.Http.GetAsync($"/api/decks/{Guid.NewGuid()}?secret-query=1");

        var id = response.Headers.GetValues(RequestLog.Header).Single();
        (await response.Content.ReadAsStringAsync()).Should().Contain(id, "the id in an error message leads to the log");
        var line = Lines().Single(l => Text(l, "requestId") == id && Text(l, "event") == "http.request");
        Text(line, "userId").Should().Be(student.UserId.ToString());
        line.GetProperty("status").GetInt32().Should().Be(404);
        Text(line, "time").Should().EndWith("Z");
        Text(line, "path").Should().StartWith("/api/decks/").And.NotContain("secret-query");
    }

    [Fact]
    public async Task SignIns_AndDeletions_AreLogged_WithTheSameRequestIdAsTheRequest()
    {
        var student = await StudentClient.RegisterAsync(_factory);
        var deck = await student.CreateDeckAsync("A very private title");
        await student.Http.DeleteAsync($"/api/decks/{deck.Id}");
        await student.Http.LoginAsync(student.Email, "wrong-password-1");
        await student.Http.LoginAsync("typed-by-mistake@uni.test", "wrong-password-1");

        var audit = Lines().Where(l => Text(l, "event") == "audit").ToList();
        audit.Select(l => (Text(l, "action"), Text(l, "outcome"))).Should().Contain([("Register", "Success"), ("DeleteDeck", "Success"), ("SignIn", "Denied")]);
        var deletion = audit.Single(l => Text(l, "action") == "DeleteDeck");
        Text(deletion, "actorId").Should().Be(student.UserId.ToString());
        Lines().Should().Contain(l => Text(l, "event") == "http.request" && Text(l, "requestId") == Text(deletion, "requestId"));
        Lines().Should().ContainSingle(l => Text(l, "event") == "auth.unknown_email");
    }

    [Fact]
    public async Task NoSecretsOrContent_GetIntoTheFiles()
    {
        var student = await StudentClient.RegisterAsync(_factory);
        await student.CreateDeckAsync("A very private title");
        await student.Http.RefreshAsync(student.RefreshCookie);
        await student.Http.LoginAsync(student.Email, "wrong-password-1");

        var all = string.Join('\n', RawLines());

        all.Should().NotContain(AuthApi.Password).And.NotContain("wrong-password-1").And.NotContain(student.AccessToken).And.NotContain(student.RefreshCookie)
            .And.NotContain(student.Email).And.NotContain(StudyForgeApiFactory.AdminEmail).And.NotContain("private title");
    }

    [Fact]
    public async Task TheAddressOfTheVisitor_ComesFromTheWebServer_AndCannotForgeALine()
    {
        var http = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/decks/%0A%7B%22event%22:%22audit%22%7D");

        (await http.SendAsync(request)).StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.NotFound);

        Lines().Should().NotContain(l => Text(l, "event") == "audit" && Text(l, "time") == null);
    }

    [Theory]
    [InlineData("failed for Bearer abc.def", "failed for [removed]")]
    [InlineData("token eyJhbGciOi.eyJzdWIi.sig-nature", "token [removed]")]
    [InlineData("account olena.k@uni.test blocked", "account [removed] blocked")]
    [InlineData("40 cards @ 3 decks", "40 cards @ 3 decks")]
    public void TheRedactor_RemovesTokensAndEmails(string text, string expected) => LogRedactor.Clean(text).Should().Be(expected);

    private static string? Text(JsonElement line, string name) => line.TryGetProperty(name, out var value) ? value.GetString() : null;

    private List<JsonElement> Lines() => [.. RawLines().Select(l => JsonDocument.Parse(l).RootElement)];

    private List<string> RawLines() => [.. JsonFileLoggerProvider.FilesIn(_folder).SelectMany(path =>
    {
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    })];
}
