using System.Net;
using System.Text;

namespace StudyForge.Infrastructure.Tests.Generation;

/// <summary>Stands in for the network: a test decides the answer to every request.</summary>
internal sealed class StubHandler(Func<HttpRequestMessage, string, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
{
    public StubHandler(Func<string, string, HttpResponseMessage> answer)
        : this((request, body, _) => Task.FromResult(answer(request.RequestUri!.AbsolutePath, body)))
    {
    }

    public List<(string Path, string Body, HttpRequestMessage Request)> Calls { get; } = [];

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        Calls.Add((request.RequestUri!.AbsolutePath, body, request));
        return await answer(request, body, cancellationToken);
    }
}
