using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;

namespace StudyForge.Api.IntegrationTests.Documents;

public sealed class DocumentEndpointsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private string StoredFile(Guid ownerId, DocumentDto document) =>
        Path.Combine(factory.StoragePath, ownerId.ToString("N"), $"{document.Id:N}.{(document.FileType switch { DocumentFileType.Pdf => "pdf", DocumentFileType.Docx => "docx", _ => "txt" })}");

    [Fact]
    public async Task UploadedUkrainianPdf_IsExtractedChunkedAndStored()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await student.UploadAsync(deck.Id, "cell-membrane-uk.pdf", DocumentApi.Sample("cell-membrane-uk.pdf"));

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var uploaded = (await response.ReadAsync<DocumentDto>())!;
        response.Headers.Location!.AbsolutePath.Should().Be($"/api/documents/{uploaded.Id}");
        uploaded.Status.Should().BeOneOf(DocumentStatus.Uploaded, DocumentStatus.Extracting, DocumentStatus.Chunked);
        uploaded.FileName.Should().Be("cell-membrane-uk.pdf");
        File.Exists(StoredFile(student.UserId, uploaded)).Should().BeTrue();

        var processed = await student.WaitUntilProcessedAsync(uploaded.Id);

        processed.Status.Should().Be(DocumentStatus.Chunked, processed.ErrorMessage);
        processed.PageCount.Should().Be(2);
        processed.ChunkCount.Should().BeGreaterThan(1);
        processed.ProcessedAt.Should().NotBeNull();
        var chunks = await student.ChunksAsync(uploaded.Id);
        chunks.Select(c => c.Order).Should().BeInAscendingOrder().And.HaveCount(processed.ChunkCount);
        chunks.Should().Contain(c => c.Heading == "Тема 3. Клітинна мембрана › 3.2 Функції мембрани" && c.Text.StartsWith("Бар'єрна функція"));
        string.Join(' ', chunks.Select(c => c.Text)).Should().Contain("рідинно-мозаїчною").And.NotContain("\u0138");
    }

    [Fact]
    public async Task UploadedDocx_AndWindows1251Text_AreExtractedWithHeadings()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var docx = await student.UploadOkAsync(deck.Id, "genetics-uk.docx", DocumentApi.Sample("genetics-uk.docx"));
        var txt = await student.UploadOkAsync(deck.Id, "infosec-uk-cp1251.txt", DocumentApi.Sample("infosec-uk-cp1251.txt"));

        (await student.WaitUntilProcessedAsync(docx.Id)).Status.Should().Be(DocumentStatus.Chunked);
        (await student.WaitUntilProcessedAsync(txt.Id)).Status.Should().Be(DocumentStatus.Chunked);
        (await student.ChunksAsync(docx.Id)).Select(c => c.Heading).Should().Contain("Тема 1. Спадковість і мінливість › 1.2 Закони Менделя");
        (await student.ChunksAsync(txt.Id)).Should().Contain(c => c.Heading == "Основні властивості інформації" && c.Text.Contains("Конфіденційність"));
    }

    [Fact]
    public async Task PastedText_IsProcessedLikeAFile()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await student.PostAsync($"/api/decks/{deck.Id}/documents/text", new PasteTextRequest("Lecture 7", "# Osmosis\n\nOsmosis is the diffusion of water through a membrane."));

        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var document = await student.WaitUntilProcessedAsync((await response.ReadAsync<DocumentDto>())!.Id);
        document.Should().Match<DocumentDto>(d => d.Status == DocumentStatus.Chunked && d.IsPasted && d.FileName == "Lecture 7" && d.FileType == DocumentFileType.PlainText);
        (await student.ChunksAsync(document.Id)).Should().ContainSingle().Which.Should().Match<ChunkDto>(c => c.Heading == "Osmosis");
    }

    [Theory]
    [InlineData("scanned-page.pdf", PdfTextExtractorMessages.Scanned)]
    [InlineData("invalid/truncated.pdf", "The PDF file is damaged or cannot be read.")]
    public async Task UnreadableButValidLookingFiles_FailDuringProcessing_WithAReadableMessage(string sample, string message)
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var uploaded = await student.UploadOkAsync(deck.Id, Path.GetFileName(sample), DocumentApi.Sample(sample));
        var processed = await student.WaitUntilProcessedAsync(uploaded.Id);

        processed.Status.Should().Be(DocumentStatus.Failed);
        processed.ErrorMessage.Should().StartWith(message);
        (await student.ChunksAsync(uploaded.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task FailedDocument_CanBeRetried_AndFailsAgainForTheSameReason()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var uploaded = await student.UploadOkAsync(deck.Id, "scan.pdf", DocumentApi.Sample("scanned-page.pdf"));
        await student.WaitUntilProcessedAsync(uploaded.Id);

        var retry = await student.PostAsync($"/api/documents/{uploaded.Id}/retry");

        retry.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await retry.ReadAsync<DocumentDto>())!.Status.Should().BeOneOf(DocumentStatus.Uploaded, DocumentStatus.Extracting, DocumentStatus.Failed);
        (await student.WaitUntilProcessedAsync(uploaded.Id)).Status.Should().Be(DocumentStatus.Failed);
        (await student.PostAsync($"/api/documents/{uploaded.Id}/retry")).StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task RetryOfADocumentThatDidNotFail_Returns409()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var uploaded = await student.UploadOkAsync(deck.Id, "a.txt", Encoding.UTF8.GetBytes("Plain notes about cells and tissues."));
        await student.WaitUntilProcessedAsync(uploaded.Id);

        (await student.PostAsync($"/api/documents/{uploaded.Id}/retry")).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("invalid/renamed-text.pdf", "renamed-text.pdf", "The file is not a valid PDF document.")]
    [InlineData("invalid/broken.docx", "broken.docx", "The file is not a valid Word (.docx) document.")]
    [InlineData("invalid/random-bytes.txt", "random-bytes.txt", "The file does not contain readable text. Save it as UTF-8 text and try again.")]
    [InlineData("invalid/lecture-slides.pptx", "lecture-slides.pptx", "Unsupported file type. Upload a PDF, DOCX or TXT file.")]
    [InlineData("invalid/empty.txt", "empty.txt", "The file is empty.")]
    [InlineData("photosynthesis-en.pdf", "photosynthesis.docx", "The file is not a valid Word (.docx) document.")]
    public async Task InvalidUploads_Return400WithAFileError_AndStoreNothing(string sample, string uploadAs, string message)
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await student.UploadAsync(deck.Id, uploadAs, DocumentApi.Sample(sample));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors["file"].Should().Equal(message);
        (await student.GetAsync<List<DocumentDto>>($"/api/decks/{deck.Id}/documents")).Should().BeEmpty();
        Directory.Exists(Path.Combine(factory.StoragePath, student.UserId.ToString("N"))).Should().BeFalse();
    }

    [Fact]
    public async Task UploadWithoutAFile_Returns400()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var response = await student.Http.PostAsync($"/api/decks/{deck.Id}/documents", new MultipartFormDataContent { { new StringContent("x"), "other" } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors.Should().ContainKey("file");
    }

    [Fact]
    public async Task FileOverTenMegabytes_IsRejectedWith413()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var content = Encoding.UTF8.GetBytes(new string('a', (int)Document.MaxSizeBytes + 100_000));

        var response = await student.UploadAsync(deck.Id, "huge.txt", content);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.ReadAsync<ProblemDetails>())!.Detail.Should().Be("The file is larger than 10 MB.");
        (await student.GetAsync<List<DocumentDto>>($"/api/decks/{deck.Id}/documents")).Should().BeEmpty();
    }

    [Fact]
    public async Task FileJustOverTenMegabytes_IsRejectedByTheService()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var content = Encoding.UTF8.GetBytes(new string('a', (int)Document.MaxSizeBytes + 1));

        var response = await student.UploadAsync(deck.Id, "huge.txt", content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ReadAsync<ValidationProblemDetails>())!.Errors["file"].Should().Equal("The file is larger than 10 MB.");
    }

    [Fact]
    public async Task FileNameWithPathTraversal_IsStoredUnderAServerKeyWithACleanName()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();

        var document = await student.UploadOkAsync(deck.Id, "../../../outside\u202E.txt", Encoding.UTF8.GetBytes("Safe content about mitochondria."));

        document.FileName.Should().Be("outside.txt");
        File.Exists(StoredFile(student.UserId, document)).Should().BeTrue();
        File.Exists(Path.Combine(factory.StoragePath, "..", "outside.txt")).Should().BeFalse();
        Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories).Should().OnlyContain(f => !f.Contains("outside", StringComparison.Ordinal));
    }

    [Fact]
    public async Task List_ShowsTheDecksMaterialsNewestFirst()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var first = await student.UploadOkAsync(deck.Id, "first.txt", Encoding.UTF8.GetBytes("First notes about cells."));
        var second = await student.UploadOkAsync(deck.Id, "second.txt", Encoding.UTF8.GetBytes("Second notes about tissues."));

        var list = await student.GetAsync<List<DocumentDto>>($"/api/decks/{deck.Id}/documents");

        list!.Select(d => d.Id).Should().Equal(second.Id, first.Id);
    }

    [Fact]
    public async Task ArchivedDeck_RefusesNewMaterials_ButStillListsOldOnes()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "notes.txt", Encoding.UTF8.GetBytes("Notes written before archiving."));
        await student.WaitUntilProcessedAsync(document.Id);
        await student.PostAsync($"/api/decks/{deck.Id}/archive");

        (await student.UploadAsync(deck.Id, "late.txt", Encoding.UTF8.GetBytes("Too late for this deck."))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.PostAsync($"/api/decks/{deck.Id}/documents/text", new PasteTextRequest(null, "Also too late for this deck."))).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.Http.DeleteAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await student.GetAsync<List<DocumentDto>>($"/api/decks/{deck.Id}/documents")).Should().ContainSingle();
    }

    [Fact]
    public async Task DeletingADocument_RemovesItsRowChunksAndFile()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var document = await student.UploadOkAsync(deck.Id, "notes.txt", Encoding.UTF8.GetBytes("Notes that will be deleted soon."));
        await student.WaitUntilProcessedAsync(document.Id);
        var file = StoredFile(student.UserId, document);
        File.Exists(file).Should().BeTrue();

        (await student.Http.DeleteAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        File.Exists(file).Should().BeFalse();
        (await student.Http.GetAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await student.Http.GetAsync($"/api/documents/{document.Id}/chunks")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletingADeck_RemovesTheFilesOfAllItsMaterials()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        var keep = await student.CreateDeckAsync("Keep");
        var a = await student.UploadOkAsync(deck.Id, "a.pdf", DocumentApi.Sample("photosynthesis-en.pdf"));
        var b = await student.UploadOkAsync(deck.Id, "b.txt", Encoding.UTF8.GetBytes("Second material of the deck."));
        var other = await student.UploadOkAsync(keep.Id, "c.txt", Encoding.UTF8.GetBytes("Material of another deck."));
        await student.WaitUntilProcessedAsync(a.Id);
        await student.WaitUntilProcessedAsync(b.Id);

        (await student.Http.DeleteAsync($"/api/decks/{deck.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        File.Exists(StoredFile(student.UserId, a)).Should().BeFalse();
        File.Exists(StoredFile(student.UserId, b)).Should().BeFalse();
        File.Exists(StoredFile(student.UserId, other)).Should().BeTrue();
        (await student.Http.GetAsync($"/api/documents/{a.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AnotherStudent_CannotSeeOrChangeMaterials()
    {
        var owner = await StudentClient.RegisterAsync(factory);
        var intruder = await StudentClient.RegisterAsync(factory);
        var deck = await owner.CreateDeckAsync();
        var document = await owner.UploadOkAsync(deck.Id, "private.txt", Encoding.UTF8.GetBytes("Private lecture notes of the owner."));
        await owner.WaitUntilProcessedAsync(document.Id);

        (await intruder.Http.GetAsync($"/api/decks/{deck.Id}/documents")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.Http.GetAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.Http.GetAsync($"/api/documents/{document.Id}/chunks")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.PostAsync($"/api/documents/{document.Id}/retry")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.Http.DeleteAsync($"/api/documents/{document.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.UploadAsync(deck.Id, "spam.txt", Encoding.UTF8.GetBytes("Text pushed into someone else's deck."))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.PostAsync($"/api/decks/{deck.Id}/documents/text", new PasteTextRequest(null, "Text pushed into someone else's deck."))).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await owner.GetAsync<List<DocumentDto>>($"/api/decks/{deck.Id}/documents")).Should().ContainSingle();
        File.Exists(StoredFile(owner.UserId, document)).Should().BeTrue();
    }

    [Fact]
    public async Task DocumentEndpoints_RequireAuthentication()
    {
        var anonymous = factory.CreateClient();
        var id = Guid.NewGuid();

        (await anonymous.GetAsync($"/api/documents/{id}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/decks/{id}/documents")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"/api/decks/{id}/documents", new MultipartFormDataContent())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

/// <summary>Messages the tests expect from the extractors.</summary>
internal static class PdfTextExtractorMessages
{
    public const string Scanned = "This PDF has no text layer";
}
