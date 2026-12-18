using StudyForge.Domain.Documents;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Documents;

public sealed class DocumentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    private static Document NewDocument(long size = 1024) =>
        Document.Create(Guid.NewGuid(), Guid.NewGuid(), "Lecture 1.pdf", DocumentFileType.Pdf, false, size, "owner/doc.pdf", Now);

    private static Document InState(DocumentStatus status)
    {
        var document = NewDocument();
        switch (status)
        {
            case DocumentStatus.Uploaded:
                break;
            case DocumentStatus.Extracting:
                document.StartExtraction(Now);
                break;
            case DocumentStatus.Chunked:
                document.StartExtraction(Now);
                document.CompleteExtraction(3, 1000, 2, Now);
                break;
            case DocumentStatus.Generating:
                document.StartExtraction(Now);
                document.CompleteExtraction(3, 1000, 2, Now);
                document.StartGeneration(Now);
                break;
            case DocumentStatus.Ready:
                document.StartExtraction(Now);
                document.CompleteExtraction(3, 1000, 2, Now);
                document.StartGeneration(Now);
                document.CompleteGeneration(Now);
                break;
            case DocumentStatus.Failed:
                document.Fail("Broken.", Now);
                break;
        }

        return document;
    }

    [Fact]
    public void Create_StartsUploaded_WithItsValues()
    {
        var document = NewDocument();

        document.Status.Should().Be(DocumentStatus.Uploaded);
        document.FileName.Should().Be("Lecture 1.pdf");
        document.FileType.Should().Be(DocumentFileType.Pdf);
        document.StorageKey.Should().Be("owner/doc.pdf");
        document.CreatedAt.Should().Be(Now);
        document.ProcessingAttempts.Should().Be(0);
        document.ErrorMessage.Should().BeNull();
        document.IsProcessing.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, "The file is empty.")]
    [InlineData(Document.MaxSizeBytes + 1, "The file is larger than 10 MB.")]
    public void Create_RejectsSizesOutsideTheLimit(long size, string message)
    {
        var act = () => NewDocument(size);

        act.Should().Throw<DomainValidationException>().Which.Message.Should().Be(message);
    }

    [Fact]
    public void Create_AcceptsExactlyTenMegabytes() => NewDocument(Document.MaxSizeBytes).SizeBytes.Should().Be(10 * 1024 * 1024);

    [Fact]
    public void Create_RejectsTooLongName()
    {
        var act = () => Document.Create(Guid.NewGuid(), Guid.NewGuid(), new string('a', 256), DocumentFileType.Pdf, false, 1, "k/k.pdf", Now);

        act.Should().Throw<DomainValidationException>().Which.Field.Should().Be("fileName");
    }

    [Fact]
    public void Pipeline_UploadedExtractingChunkedGeneratingReady()
    {
        var document = NewDocument();

        document.StartExtraction(Now);
        document.Status.Should().Be(DocumentStatus.Extracting);
        document.IsProcessing.Should().BeTrue();
        document.ProcessingAttempts.Should().Be(1);

        document.CompleteExtraction(12, 34_000, 9, Now.AddSeconds(5));
        document.Status.Should().Be(DocumentStatus.Chunked);
        document.PageCount.Should().Be(12);
        document.CharacterCount.Should().Be(34_000);
        document.ChunkCount.Should().Be(9);
        document.ProcessedAt.Should().Be(Now.AddSeconds(5));
        document.UpdatedAt.Should().Be(Now.AddSeconds(5));

        document.StartGeneration(Now);
        document.Status.Should().Be(DocumentStatus.Generating);
        document.CompleteGeneration(Now);
        document.Status.Should().Be(DocumentStatus.Ready);
        document.StartGeneration(Now);
        document.Status.Should().Be(DocumentStatus.Generating);
    }

    [Theory]
    [InlineData(DocumentStatus.Uploaded)]
    [InlineData(DocumentStatus.Extracting)]
    public void Fail_IsAllowedWhileQueuedOrExtracting(DocumentStatus from)
    {
        var document = InState(from);

        document.Fail("  The PDF is damaged.  ", Now);

        document.Status.Should().Be(DocumentStatus.Failed);
        document.ErrorMessage.Should().Be("The PDF is damaged.");
        document.IsProcessing.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, DocumentStatus.Ready)]
    [InlineData(false, DocumentStatus.Chunked)]
    public void AbortGeneration_NeverFailsTheDocument_SoARetryCannotReplaceTheChunksOfItsCards(bool hasCards, DocumentStatus expected)
    {
        var document = InState(DocumentStatus.Generating);

        document.AbortGeneration(hasCards, Now);

        document.Status.Should().Be(expected);
        document.Invoking(d => d.Retry(Now)).Should().Throw<InvalidStateTransitionException>();
        document.Invoking(d => d.AbortGeneration(hasCards, Now)).Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Fail_ShortensLongMessages_AndDefaultsBlankOnes()
    {
        var a = InState(DocumentStatus.Extracting);
        a.Fail(new string('x', 2000), Now);
        a.ErrorMessage.Should().HaveLength(Document.ErrorMessageMaxLength).And.EndWith("…");

        var b = InState(DocumentStatus.Extracting);
        b.Fail("  ", Now);
        b.ErrorMessage.Should().Be("Processing failed.");
    }

    [Fact]
    public void Retry_ReturnsAFailedDocumentToTheQueue_AndResetsAttempts()
    {
        var document = InState(DocumentStatus.Extracting);
        document.Fail("Timeout", Now);

        document.Retry(Now);

        document.Status.Should().Be(DocumentStatus.Uploaded);
        document.ErrorMessage.Should().BeNull();
        document.ProcessingAttempts.Should().Be(0);
    }

    [Fact]
    public void Requeue_PutsAnInterruptedDocumentBack_KeepingTheAttemptCount()
    {
        var document = InState(DocumentStatus.Extracting);

        document.Requeue(Now);
        document.StartExtraction(Now);

        document.Status.Should().Be(DocumentStatus.Extracting);
        document.ProcessingAttempts.Should().Be(2);
    }

    public static TheoryData<DocumentStatus, string> InvalidTransitions => new()
    {
        { DocumentStatus.Extracting, nameof(Document.StartExtraction) },
        { DocumentStatus.Chunked, nameof(Document.StartExtraction) },
        { DocumentStatus.Failed, nameof(Document.StartExtraction) },
        { DocumentStatus.Uploaded, nameof(Document.CompleteExtraction) },
        { DocumentStatus.Chunked, nameof(Document.CompleteExtraction) },
        { DocumentStatus.Uploaded, nameof(Document.Requeue) },
        { DocumentStatus.Chunked, nameof(Document.Requeue) },
        { DocumentStatus.Uploaded, nameof(Document.StartGeneration) },
        { DocumentStatus.Extracting, nameof(Document.StartGeneration) },
        { DocumentStatus.Generating, nameof(Document.StartGeneration) },
        { DocumentStatus.Failed, nameof(Document.StartGeneration) },
        { DocumentStatus.Chunked, nameof(Document.CompleteGeneration) },
        { DocumentStatus.Chunked, nameof(Document.Fail) },
        { DocumentStatus.Ready, nameof(Document.Fail) },
        { DocumentStatus.Generating, nameof(Document.Fail) },
        { DocumentStatus.Failed, nameof(Document.Fail) },
        { DocumentStatus.Uploaded, nameof(Document.Retry) },
        { DocumentStatus.Chunked, nameof(Document.Retry) },
        { DocumentStatus.Extracting, nameof(Document.Retry) },
    };

    [Theory]
    [MemberData(nameof(InvalidTransitions))]
    public void InvalidTransitions_Throw_AndKeepTheState(DocumentStatus from, string action)
    {
        var document = InState(from);
        Action act = action switch
        {
            nameof(Document.StartExtraction) => () => document.StartExtraction(Now),
            nameof(Document.CompleteExtraction) => () => document.CompleteExtraction(null, 10, 1, Now),
            nameof(Document.Requeue) => () => document.Requeue(Now),
            nameof(Document.StartGeneration) => () => document.StartGeneration(Now),
            nameof(Document.CompleteGeneration) => () => document.CompleteGeneration(Now),
            nameof(Document.Fail) => () => document.Fail("x", Now),
            _ => () => document.Retry(Now),
        };

        act.Should().Throw<InvalidStateTransitionException>()
            .Which.Should().Match<InvalidStateTransitionException>(e => e.FromState == from.ToString() && e.Action == action);
        document.Status.Should().Be(from);
    }

    [Fact]
    public void CompleteExtraction_RequiresAtLeastOneChunk()
    {
        var document = InState(DocumentStatus.Extracting);

        var act = () => document.CompleteExtraction(1, 10, 0, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
        document.Status.Should().Be(DocumentStatus.Extracting);
    }
}
