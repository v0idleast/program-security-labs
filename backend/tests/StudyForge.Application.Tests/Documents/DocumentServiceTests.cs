using System.Text;
using StudyForge.Application.Auditing;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Application.Tests.Auditing;
using StudyForge.Application.Tests.Decks;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Tests.Documents;

public sealed class DocumentServiceTests
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 3, 9, 0, 0, TimeSpan.Zero));
    private readonly TestUser _user = new(Guid.NewGuid());
    private readonly InMemoryDecks _decks = new();
    private readonly InMemoryDocuments _documents = new();
    private readonly InMemoryChunks _chunks = new();
    private readonly FakeFileStorage _storage = new();
    private readonly DocumentSettings _settings = new();
    private readonly RecordingQueue _queue = new();
    private readonly DocumentService _service;
    private readonly Deck _deck;

    public DocumentServiceTests()
    {
        _service = new DocumentService(_decks, _documents, _chunks, _storage, _queue, _settings, new AuditTrail(new InMemoryAuditLog(), _clock), _user, _clock);
        _deck = AddDeck(_user.Id);
    }

    private Deck AddDeck(Guid owner)
    {
        var deck = Deck.Create(owner, "Biology", null, null, _clock.UtcNow);
        _decks.Add(deck);
        return deck;
    }

    private static UploadedFile File(string name, byte[] content, long? claimedLength = null) =>
        new(name, claimedLength ?? content.Length, new MemoryStream(content));

    private Task<DocumentDto> UploadTextAsync(string name = "notes.txt", string text = "Cells are the units of life.") =>
        _service.UploadAsync(_deck.Id, File(name, TestFiles.Utf8(text)), default);

    private static void ShouldFailOn(Func<Task> act, string field, string message) =>
        act.Should().ThrowAsync<RequestValidationException>().Result.Which.Errors[field].Should().Equal(message);

    [Fact]
    public async Task Upload_StoresTheFileUnderAServerKey_CreatesAQueuedDocument_AndQueuesIt()
    {
        var dto = await _service.UploadAsync(_deck.Id, File("../../Lecture 1.PDF", TestFiles.Pdf), default);

        var document = _documents.Items.Should().ContainSingle().Subject;
        document.Status.Should().Be(DocumentStatus.Uploaded);
        document.FileName.Should().Be("Lecture 1.PDF");
        document.FileType.Should().Be(DocumentFileType.Pdf);
        document.StorageKey.Should().Be($"{_user.Id:N}/{document.Id:N}.pdf");
        _storage.Files[document.StorageKey].Should().Equal(TestFiles.Pdf);
        _queue.Queued.Should().Equal(document.Id);
        dto.Should().Be(DocumentDto.From(document));
    }

    [Fact]
    public async Task Upload_RejectsEmptyTooLargeAndMismatchedFiles_WithoutStoringAnything()
    {
        ShouldFailOn(() => _service.UploadAsync(_deck.Id, File("a.txt", []), default), "file", "The file is empty.");
        ShouldFailOn(() => _service.UploadAsync(_deck.Id, File("a.pdf", TestFiles.Pdf, Document.MaxSizeBytes + 1), default), "file", DocumentService.TooLargeMessage);
        // The request claims a small file but streams more than 10 MB: the stream is what counts.
        ShouldFailOn(() => _service.UploadAsync(_deck.Id, File("a.txt", new byte[Document.MaxSizeBytes + 10], claimedLength: 5), default), "file", DocumentService.TooLargeMessage);
        ShouldFailOn(() => _service.UploadAsync(_deck.Id, File("a.pdf", TestFiles.Utf8("not a pdf at all")), default), "file", "The file is not a valid PDF document.");

        await Task.CompletedTask;
        _storage.Files.Should().BeEmpty();
        _documents.Items.Should().BeEmpty();
        _queue.Queued.Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_IntoAnotherStudentsDeck_IsNotFound()
    {
        var foreign = AddDeck(Guid.NewGuid());

        await FluentActions.Invoking(() => _service.UploadAsync(foreign.Id, File("a.txt", TestFiles.Utf8("some text here")), default))
            .Should().ThrowAsync<EntityNotFoundException>();
        _storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_IntoAnArchivedDeck_IsAnInvalidTransition()
    {
        _deck.Archive(_clock.UtcNow);

        await FluentActions.Invoking(() => UploadTextAsync()).Should().ThrowAsync<InvalidStateTransitionException>();
        _storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_DeletesTheStoredFile_WhenSavingTheDocumentFails()
    {
        _documents.FailNextSaveAsDeleted = true;

        await FluentActions.Invoking(() => UploadTextAsync()).Should().ThrowAsync<ConflictException>();

        _storage.Files.Should().BeEmpty();
        _storage.Deleted.Should().ContainSingle();
        _queue.Queued.Should().BeEmpty();
    }

    [Fact]
    public async Task Paste_StoresUtf8Text_WithTitleOrDefault()
    {
        var titled = await _service.PasteAsync(_deck.Id, new PasteTextRequest("Lecture 4 notes", "  Мітоз — поділ клітини на дві дочірні.  "), default);
        var untitled = await _service.PasteAsync(_deck.Id, new PasteTextRequest(null, "Meiosis halves the chromosome number."), default);

        titled.FileName.Should().Be("Lecture 4 notes");
        titled.IsPasted.Should().BeTrue();
        titled.FileType.Should().Be(DocumentFileType.PlainText);
        var stored = _documents.Items.Single(d => d.Id == titled.Id);
        Encoding.UTF8.GetString(_storage.Files[stored.StorageKey]).Should().Be("Мітоз — поділ клітини на дві дочірні.");
        titled.SizeBytes.Should().Be(_storage.Files[stored.StorageKey].Length);
        untitled.FileName.Should().Be("Pasted text");
        _queue.Queued.Should().Equal(titled.Id, untitled.Id);
    }

    [Fact]
    public async Task Paste_RejectsTooShortText()
    {
        ShouldFailOn(() => _service.PasteAsync(_deck.Id, new PasteTextRequest(null, "   too short    "), default), "text", "Paste between 20 and 200,000 characters of text.");
        await Task.CompletedTask;
        _documents.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task List_ReturnsTheDecksMaterialsNewestFirst()
    {
        var first = await UploadTextAsync("first.txt");
        _clock.UtcNow = _clock.UtcNow.AddMinutes(1);
        var second = await UploadTextAsync("second.txt");
        var otherDeck = AddDeck(_user.Id);
        await _service.UploadAsync(otherDeck.Id, File("other.txt", TestFiles.Utf8("other deck text")), default);

        var list = await _service.ListAsync(_deck.Id, default);

        list.Select(d => d.Id).Should().Equal(second.Id, first.Id);
    }

    [Fact]
    public async Task AnotherStudentsDocument_IsNotFoundForEveryAction()
    {
        var mine = await UploadTextAsync();
        _user.Id = Guid.NewGuid();

        await FluentActions.Invoking(() => _service.GetAsync(mine.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Invoking(() => _service.ListChunksAsync(mine.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Invoking(() => _service.RetryAsync(mine.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Invoking(() => _service.DeleteAsync(mine.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        await FluentActions.Invoking(() => _service.ListAsync(_deck.Id, default)).Should().ThrowAsync<EntityNotFoundException>();
        _documents.Items.Should().ContainSingle();
        _storage.Files.Should().ContainSingle();
    }

    [Fact]
    public async Task ListChunks_ReturnsChunksInOrder()
    {
        var dto = await UploadTextAsync();
        _chunks.Add(Chunk.Create(dto.Id, 1, new ChunkText("B", "second", 2)));
        _chunks.Add(Chunk.Create(dto.Id, 0, new ChunkText("A", "first", 2)));

        var chunks = await _service.ListChunksAsync(dto.Id, default);

        chunks.Select(c => c.Text).Should().Equal("first", "second");
    }

    [Fact]
    public async Task Retry_QueuesAFailedDocumentAgain()
    {
        var dto = await UploadTextAsync();
        _documents.Items.Single().Fail("Broken.", _clock.UtcNow);
        _queue.Queued.Clear();

        var retried = await _service.RetryAsync(dto.Id, default);

        retried.Status.Should().Be(DocumentStatus.Uploaded);
        retried.ErrorMessage.Should().BeNull();
        _queue.Queued.Should().Equal(dto.Id);
    }

    [Fact]
    public async Task Retry_OfADocumentThatHasNotFailed_IsAnInvalidTransition()
    {
        var dto = await UploadTextAsync();

        await FluentActions.Invoking(() => _service.RetryAsync(dto.Id, default)).Should().ThrowAsync<InvalidStateTransitionException>();
    }

    [Fact]
    public async Task Delete_RemovesTheDocumentAndThenItsFile()
    {
        var dto = await UploadTextAsync();
        var key = _documents.Items.Single().StorageKey;

        await _service.DeleteAsync(dto.Id, default);

        _documents.Items.Should().BeEmpty();
        _storage.Deleted.Should().Equal(key);
        _storage.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task Delete_WhileBeingProcessed_IsAConflict()
    {
        var dto = await UploadTextAsync();
        _documents.Items.Single().StartExtraction(_clock.UtcNow);

        await FluentActions.Invoking(() => _service.DeleteAsync(dto.Id, default)).Should().ThrowAsync<ConflictException>();
        _storage.Files.Should().ContainSingle();
    }

    [Fact]
    public async Task Delete_InAnArchivedDeck_IsAnInvalidTransition()
    {
        var dto = await UploadTextAsync();
        _deck.Archive(_clock.UtcNow);

        await FluentActions.Invoking(() => _service.DeleteAsync(dto.Id, default)).Should().ThrowAsync<InvalidStateTransitionException>();
        _documents.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Upload_BeyondTheStorageLimit_IsRefusedWithoutStoringTheFile()
    {
        _settings.MaxStorageMbPerStudent = 1;
        await _service.UploadAsync(_deck.Id, File("a.txt", Encoding.UTF8.GetBytes(new string('a', 700_000))), default);

        (await FluentActions.Invoking(() => _service.UploadAsync(_deck.Id, File("b.txt", Encoding.UTF8.GetBytes(new string('b', 700_000))), default))
            .Should().ThrowAsync<RequestValidationException>()).Which.Errors["file"].Single().Should().Contain("1 MB");

        _storage.Files.Should().ContainSingle();
        _documents.Items.Should().ContainSingle();
    }
}
