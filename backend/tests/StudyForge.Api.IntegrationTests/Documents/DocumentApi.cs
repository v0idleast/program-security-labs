using System.Net.Http.Headers;
using System.Net.Http.Json;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Api.IntegrationTests.Documents;

/// <summary>Upload and polling helpers for the documents endpoints.</summary>
internal static class DocumentApi
{
    public static byte[] Sample(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", name));

    public static Task<HttpResponseMessage> UploadAsync(this StudentClient student, Guid deckId, string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(file, "file", fileName);
        return student.Http.PostAsync($"/api/decks/{deckId}/documents", form);
    }

    public static async Task<DocumentDto> UploadOkAsync(this StudentClient student, Guid deckId, string fileName, byte[] content)
    {
        var response = await student.UploadAsync(deckId, fileName, content);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        return (await response.ReadAsync<DocumentDto>())!;
    }

    /// <summary>Polls the document like the UI does until processing has finished (or the time is up).</summary>
    public static async Task<DocumentDto> WaitUntilProcessedAsync(this StudentClient student, Guid documentId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (true)
        {
            var document = (await student.GetAsync<DocumentDto>($"/api/documents/{documentId}"))!;
            if (document.Status is not (DocumentStatus.Uploaded or DocumentStatus.Extracting) || DateTime.UtcNow > deadline)
            {
                return document;
            }

            await Task.Delay(50);
        }
    }

    public static async Task<IReadOnlyList<ChunkDto>> ChunksAsync(this StudentClient student, Guid documentId) =>
        (await student.Http.GetFromJsonAsync<List<ChunkDto>>($"/api/documents/{documentId}/chunks", ApiJson.Options))!;
}
