using Microsoft.Extensions.DependencyInjection;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Generation;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Admin;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Generation;
using StudyForge.Infrastructure.Generation;
using StudyForge.Infrastructure.Persistence;

namespace StudyForge.Api.IntegrationTests.Admin;

public sealed class AdminAiTests : IDisposable
{
    private readonly FakeOllama _ollama = new();
    private readonly StudyForgeApiFactory _api;

    public AdminAiTests() => _api = new StudyForgeApiFactory { OllamaHandler = _ollama };

    public void Dispose() => _api.Dispose();

    private async Task<AdminAiDto> AiAsync() => (await (await StudentClient.AdminAsync(_api)).GetAsync<AdminAiDto>("/api/admin/ai"))!;

    [Fact]
    public async Task TheStatus_ShowsModelsAndLimits_WithoutUsingAModel()
    {
        _ollama.Installed = ["qwen3:8b"];

        var ai = await AiAsync();

        ai.Should().BeEquivalentTo(new
        {
            Provider = GenerationProvider.Ollama, IsPaid = false, IsAvailable = true, Reason = (string?)null, DefaultDailyQuota = 200, MaxCardsPerJob = 30, RequestTimeoutSeconds = 180, ActiveJobs = 0,
        });
        ai.Models.Select(m => (m.Name, m.IsDefault, m.IsInstalled)).Should().Equal(("qwen3:8b", true, true), ("qwen3:4b", false, false));
        ai.Models[0].Should().BeEquivalentTo(new { SizeBytes = 5_200_000_000L, Build = "8.2B Q4_K_M" });
        ai.Models[1].Should().BeEquivalentTo(new { SizeBytes = (long?)null, Build = (string?)null });
        _ollama.Chats.Should().Be(0);
        _ollama.Paths.Should().OnlyContain(p => p == "/api/tags", "nothing is downloaded, loaded or asked");
    }

    [Fact]
    public async Task WithoutOllama_TheStatusSaysSo()
    {
        _ollama.IsRunning = false;
        (await AiAsync()).Should().BeEquivalentTo(new { IsAvailable = false, Reason = OllamaClient.NotRunningMessage });

        _ollama.IsRunning = true;
        _ollama.Installed = [];
        var ai = await AiAsync();
        ai.IsAvailable.Should().BeFalse();
        ai.Reason.Should().Contain("not installed");
    }

    [Fact]
    public async Task TheDefaultConfiguration_IsNeverPaid_EvenWithAKeyPresent()
    {
        Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "sk-test-PRIVATE");
        try
        {
            using var api = new StudyForgeApiFactory { OllamaHandler = new FakeOllama { IsRunning = false } };
            var admin = await StudentClient.AdminAsync(api);

            var json = await admin.Http.GetStringAsync("/api/admin/ai");

            json.Should().Contain("\"isPaid\":false").And.Contain("\"provider\":\"Ollama\"").And.NotContain("PRIVATE").And.NotContainEquivalentOf("claude");
        }
        finally
        {
            Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", null);
        }
    }

    [Fact]
    public async Task Usage_AddsUpJobsOfTheChosenDays()
    {
        var admin = await StudentClient.AdminAsync(_api);
        var student = await StudentClient.RegisterAsync(_api);
        var deck = await student.CreateDeckAsync();
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        using (var scope = _api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StudyForgeDbContext>();
            var document = Document.Create(Guid.NewGuid(), deck.Id, "a.txt", DocumentFileType.PlainText, false, 10, $"{student.UserId:N}/{Guid.NewGuid():N}.txt", today);
            db.Documents.Add(document);

            GenerationJob Job(DateTimeOffset at, string? model, int ai, int rules, bool fallback = false, bool fail = false)
            {
                var job = GenerationJob.Create(
                    document.Id, student.UserId, 10, [CardKind.Basic], RequestedGenerator.Auto, model is null ? GenerationProvider.RuleBased : GenerationProvider.Ollama, model, at);
                job.Start(0, at);
                job.RecordStep(ai, rules, 0, 100, 50, at);
                if (fallback)
                {
                    job.NoteFallback("Ollama stopped", stopAi: true, at);
                }

                if (fail)
                {
                    job.Fail("no cards", at.AddSeconds(30));
                }
                else
                {
                    job.Complete(at.AddSeconds(30));
                }

                db.GenerationJobs.Add(job);
                return job;
            }

            Job(today, "qwen3:8b", 5, 0);
            Job(today, "qwen3:4b", 2, 3, fallback: true);
            Job(today.AddTicks(-TimeSpan.TicksPerSecond), null, 0, 4);
            Job(today.AddDays(-6), "qwen3:8b", 0, 0, fail: true);
            Job(today.AddDays(-7), "qwen3:8b", 100, 0);
            await db.SaveChangesAsync();
        }

        var usage = (await admin.GetAsync<UsageDto>("/api/admin/usage?days=7"))!;

        usage.Should().BeEquivalentTo(new { Jobs = 4, FailedJobs = 1, FallbackJobs = 1, AiCards = 7, RuleCards = 7, Seconds = 120L, InputTokens = 400L, OutputTokens = 200L });
        usage.Daily.Should().HaveCount(7);
        usage.Daily[^1].Should().Be(new UsageDayDto(DateOnly.FromDateTime(today.UtcDateTime), 7, 3));
        usage.Daily[^2].Should().BeEquivalentTo(new { AiCards = 0, RuleCards = 4 });
        usage.Models.Should().Equal(new ModelUsageDto("qwen3:8b", 2, 5), new ModelUsageDto("qwen3:4b", 1, 2));
        usage.Totals.Should().Be(new SystemTotalsDto(2, 0, 1, 0, 1, 0, 0));
        (await admin.UserAsync(student.UserId)).AiCardsToday.Should().Be(7);

        foreach (var days in new[] { "0", "366", "x" })
        {
            ((int)(await admin.Http.GetAsync($"/api/admin/usage?days={days}")).StatusCode).Should().Be(400);
        }
    }
}
