using StudyForge.Application.Documents;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Documents;

namespace StudyForge.Application.Tests.Documents;

public sealed class DocumentProcessorTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
    private readonly InMemoryDocuments _documents = new();
    private readonly InMemoryChunks _chunks = new();
    private readonly FakeFileStorage _storage = new();
    private readonly FakeExtractor _pdf = new(DocumentFileType.Pdf);
    private readonly DocumentSettings _settings = new() { MaxChunkTokens = 100, ProcessingTimeoutSeconds = 5, MaxTextCharacters = 5000 };
    private readonly DocumentProcessor _processor;

    public DocumentProcessorTests()
    {
        _processor = new DocumentProcessor(
            _documents, _chunks, _storage, new TextExtractorFactory([_pdf, new FakeExtractor(DocumentFileType.PlainText)]), _settings, _clock);
    }

    private Document AddDocument(DocumentFileType type = DocumentFileType.Pdf, bool storeFile = true)
    {
        var id = Guid.NewGuid();
        var key = $"owner/{id:N}.bin";
        var document = Document.Create(id, Guid.NewGuid(), "lecture.pdf", type, false, 100, key, _clock.UtcNow);
        _documents.Add(document);
        if (storeFile)
        {
            _storage.Files[key] = [1, 2, 3];
        }

        return document;
    }

    private void Extracts(params TextBlock[] blocks) =>
        _pdf.Behaviour = _ => Task.FromResult(new ExtractedText(blocks, PageCount: 4));

    [Fact]
    public async Task Process_ExtractsNormalisesAndChunks_ThenMarksTheDocumentChunked()
    {
        var document = AddDocument();
        Extracts(
            TextBlock.Heading("Cells", 1),
            TextBlock.Paragraph("Cells are the\nbasic units of life."),
            TextBlock.Heading("Membrane", 2),
            TextBlock.Paragraph("The mem-\nbrane controls transport."));

        var status = await _processor.ProcessAsync(document.Id, default);

        status.Should().Be(DocumentStatus.Chunked);
        document.PageCount.Should().Be(4);
        document.ChunkCount.Should().Be(2);
        document.CharacterCount.Should().Be("Cells".Length + "Cells are the basic units of life.".Length + "Membrane".Length + "The membrane controls transport.".Length);
        document.ProcessingAttempts.Should().Be(1);
        _chunks.Items.OrderBy(c => c.Order).Select(c => (c.Order, c.Heading, c.Text)).Should().Equal(
            (0, "Cells", "Cells are the basic units of life."),
            (1, "Cells › Membrane", "The membrane controls transport."));
        _chunks.Items.Should().OnlyContain(c => c.DocumentId == document.Id && c.TokenEstimate > 0);
    }

    [Fact]
    public async Task Process_UsesTheExtractorOfTheDocumentsFileType()
    {
        var document = AddDocument(DocumentFileType.PlainText);

        await _processor.ProcessAsync(document.Id, default);

        _pdf.Calls.Should().Be(0);
        document.Status.Should().Be(DocumentStatus.Chunked);
    }

    [Fact]
    public async Task Process_SkipsDocumentsThatAreNotQueued_AndUnknownIds()
    {
        var document = AddDocument();
        document.Fail("old", _clock.UtcNow);

        (await _processor.ProcessAsync(document.Id, default)).Should().Be(DocumentStatus.Failed);
        (await _processor.ProcessAsync(Guid.NewGuid(), default)).Should().BeNull();
        _pdf.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Process_ExtractionError_FailsWithItsMessage()
    {
        var document = AddDocument();
        _pdf.Behaviour = _ => throw new DocumentExtractionException("The PDF is password-protected.");

        (await _processor.ProcessAsync(document.Id, default)).Should().Be(DocumentStatus.Failed);

        document.ErrorMessage.Should().Be("The PDF is password-protected.");
        _chunks.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Process_EmptyText_Fails()
    {
        var document = AddDocument();
        Extracts(TextBlock.Paragraph(" \u200B "), TextBlock.Heading(" ", 1));

        await _processor.ProcessAsync(document.Id, default);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().Be(DocumentProcessor.NoTextMessage);
    }

    [Fact]
    public async Task Process_TooMuchText_Fails()
    {
        var document = AddDocument();
        Extracts(TextBlock.Paragraph(new string('a', 5001)));

        await _processor.ProcessAsync(document.Id, default);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().StartWith("The document is too long (5,001 characters");
    }

    [Fact]
    public async Task Process_OnlyHeadings_AreKeptAsText()
    {
        var document = AddDocument();
        Extracts(TextBlock.Heading("Agenda", 1), TextBlock.Heading("Cell cycle", 2));

        await _processor.ProcessAsync(document.Id, default);

        document.Status.Should().Be(DocumentStatus.Chunked);
        _chunks.Items.Should().ContainSingle().Which.Text.Should().Be("Agenda\n\nCell cycle");
    }

    [Fact]
    public async Task Process_MissingFile_Fails()
    {
        var document = AddDocument(storeFile: false);

        await _processor.ProcessAsync(document.Id, default);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().Be(DocumentProcessor.MissingFileMessage);
    }

    [Fact]
    public async Task Process_OverTheTimeLimit_Fails()
    {
        _settings.ProcessingTimeoutSeconds = 1;
        var document = AddDocument();
        _pdf.Behaviour = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new ExtractedText([]);
        };

        await _processor.ProcessAsync(document.Id, default);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().Be(DocumentProcessor.TimeoutMessage);
    }

    [Fact]
    public async Task Process_WhenTheApplicationStops_PutsTheDocumentBackInTheQueue()
    {
        var document = AddDocument();
        using var stopping = new CancellationTokenSource();
        _pdf.Behaviour = async token =>
        {
            await stopping.CancelAsync();
            token.ThrowIfCancellationRequested();
            return new ExtractedText([]);
        };

        await FluentActions.Invoking(() => _processor.ProcessAsync(document.Id, stopping.Token)).Should().ThrowAsync<OperationCanceledException>();

        document.Status.Should().Be(DocumentStatus.Uploaded);
        document.ProcessingAttempts.Should().Be(1);
    }

    [Fact]
    public async Task Process_UnexpectedError_FailsWithAGenericMessage_AndRethrowsForTheLog()
    {
        var document = AddDocument();
        _pdf.Behaviour = _ => throw new IndexOutOfRangeException("library bug with internal details");

        await FluentActions.Invoking(() => _processor.ProcessAsync(document.Id, default)).Should().ThrowAsync<IndexOutOfRangeException>();

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().Be(DocumentProcessor.UnexpectedErrorMessage);
    }

    [Fact]
    public async Task Process_DocumentDeletedMeanwhile_ReturnsNull()
    {
        var document = AddDocument();
        _documents.FailNextSaveAsDeleted = true;

        (await _processor.ProcessAsync(document.Id, default)).Should().BeNull();
        _pdf.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Recover_RequeuesInterruptedDocuments_FailsThoseInterruptedTooOften_AndListsTheQueueOldestFirst()
    {
        _settings.MaxProcessingAttempts = 2;
        var queuedLater = AddDocument();
        _clock.UtcNow = _clock.UtcNow.AddMinutes(-10);
        var interrupted = AddDocument();
        interrupted.StartExtraction(_clock.UtcNow);
        var crashing = AddDocument();
        crashing.StartExtraction(_clock.UtcNow);
        crashing.Requeue(_clock.UtcNow);
        crashing.StartExtraction(_clock.UtcNow);
        var done = AddDocument();
        done.StartExtraction(_clock.UtcNow);
        done.CompleteExtraction(1, 10, 1, _clock.UtcNow);

        var queue = await _processor.RecoverAsync(default);

        interrupted.Status.Should().Be(DocumentStatus.Uploaded);
        crashing.Status.Should().Be(DocumentStatus.Failed);
        crashing.ErrorMessage.Should().Be(DocumentProcessor.InterruptedMessage);
        done.Status.Should().Be(DocumentStatus.Chunked);
        queue.Should().Equal(interrupted.Id, queuedLater.Id);
    }

    [Fact]
    public void Factory_PicksByFileType_AndRejectsDuplicatesAndUnknownTypes()
    {
        var factory = new TextExtractorFactory([_pdf]);

        factory.For(DocumentFileType.Pdf).Should().BeSameAs(_pdf);
        factory.SupportedFormats.Should().Equal(DocumentFileType.Pdf);
        FluentActions.Invoking(() => factory.For(DocumentFileType.Docx)).Should().Throw<NotSupportedException>();
        FluentActions.Invoking(() => new TextExtractorFactory([_pdf, new FakeExtractor(DocumentFileType.Pdf)])).Should().Throw<ArgumentException>();
    }
}
