using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace StudyForge.Api.IntegrationTests.Generation;

/// <summary>A pretend Ollama server inside the test process; it can be told to misbehave.</summary>
internal sealed partial class FakeOllama : HttpMessageHandler
{
    private int _next;

    public bool IsRunning { get; set; } = true;

    public string[] Installed { get; set; } = ["qwen3:8b", "qwen3:4b"];

    /// <summary>While set, chat requests wait for it (or for cancellation).</summary>
    public TaskCompletionSource? Gate { get; set; }

    public string? FixedAnswer { get; set; }

    public int Chats { get; private set; }

    public int Aborted { get; private set; }

    /// <summary>Paths that were called.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> Paths { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!IsRunning)
        {
            throw new HttpRequestException("Connection refused");
        }

        Paths.Enqueue(request.RequestUri!.AbsolutePath);
        switch (request.RequestUri!.AbsolutePath)
        {
            case "/api/tags":
                return Json(new { models = Installed.Select(name => new { name, size = 5_200_000_000, details = new { parameter_size = "8.2B", quantization_level = "Q4_K_M" } }) });
            case "/api/chat":
                Chats++;
                var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
                if (Gate is { } gate)
                {
                    try
                    {
                        await gate.Task.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        Aborted++;
                        throw;
                    }
                }

                return Json(new { message = new { content = FixedAnswer ?? Answer(body) }, done_reason = "stop", prompt_eval_count = 300, eval_count = 100 });
            default:
                return Json(new { models = Array.Empty<object>() });
        }
    }

    /// <summary>Makes cards about words of the form "termN" in the lecture text.</summary>
    private string Answer(JsonElement body)
    {
        var prompt = body.GetProperty("messages")[1].GetProperty("content").GetString()!;
        var count = int.Parse(CountPattern().Match(prompt).Groups[1].Value);
        var terms = TermPattern().Matches(prompt).Select(m => m.Value).Distinct().ToList();
        var cards = Enumerable.Range(0, count).Select(_ => terms[_next++ % terms.Count]).Select(term => new { question = $"Explain {term}?", answer = $"{term} meaning", explanation = "" });
        return JsonSerializer.Serialize(new { cards });
    }

    private static HttpResponseMessage Json(object body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    [GeneratedRegex(@"Create exactly (\d+)")]
    private static partial Regex CountPattern();

    [GeneratedRegex(@"term\d+")]
    private static partial Regex TermPattern();
}
