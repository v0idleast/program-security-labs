using System.Text.Json;
using StudyForge.Api.Monitoring;

namespace StudyForge.Api.IntegrationTests.Monitoring;

public sealed class LogMonitorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static string Line(object fields, double minutesAgo = 1)
    {
        var all = JsonSerializer.SerializeToNode(fields)!.AsObject();
        all["time"] = Now.AddMinutes(-minutesAgo).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
        return all.ToJsonString();
    }

    private static IEnumerable<string> Requests(int count, int status, string user = "u1", string path = "/api/decks", double minutesAgo = 1) =>
        Enumerable.Repeat(Line(new { @event = "http.request", status, path, userId = user }, minutesAgo), count);

    private static string[] Names(IEnumerable<string> lines) => [.. LogMonitor.Check(lines, Now).Select(a => a.Name)];

    [Fact]
    public void OrdinaryUse_IsQuiet() =>
        Names([.. Requests(500, 200), .. Requests(29, 404), .. Requests(2, 500), .. Enumerable.Repeat(Line(new { @event = "auth.unknown_email" }), 9)]).Should().BeEmpty();

    [Fact]
    public void RefusedSignIns_OfKnownAndUnknownAccounts_AreCountedTogether() =>
        Names([.. Enumerable.Repeat(Line(new { @event = "auth.unknown_email" }), 5), .. Enumerable.Repeat(Line(new { @event = "audit", action = "SignIn", outcome = "Denied" }), 5)])
            .Should().Equal("sign-in");

    [Fact]
    public void OneSourceWithManyRefusals_IsReported_ButNotManySourcesWithFew()
    {
        Names(Requests(30, 404)).Should().Equal("refused");
        Names(Enumerable.Range(0, 30).SelectMany(i => Requests(5, 403, $"u{i}"))).Should().BeEmpty();
    }

    [Fact]
    public void EveryOtherIndicator_HasItsAlert()
    {
        Names(Requests(3, 500)).Should().Equal("server-errors");
        Names(Requests(20, 200, path: "/api/decks/1/export")).Should().Equal("export");
        Names([Line(new { @event = "auth.token_reuse" })]).Should().Equal("token-reuse");
        Names([Line(new { @event = "backup.failed" })]).Should().Equal("backup");
        Names(["not json", "{}"]).Should().Equal("log");
    }

    [Fact]
    public void OldEvents_DoNotCount() => Names(Requests(100, 500, minutesAgo: 16)).Should().BeEmpty();
}
