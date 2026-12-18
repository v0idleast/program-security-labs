using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Tests.Documents;

public sealed class ChunkTests
{
    [Fact]
    public void Create_CopiesTheChunkContent()
    {
        var documentId = Guid.NewGuid();

        var chunk = Chunk.Create(documentId, 2, new ChunkText("Cells › Membrane", "The membrane controls transport.", 9));

        chunk.DocumentId.Should().Be(documentId);
        chunk.Order.Should().Be(2);
        chunk.Heading.Should().Be("Cells › Membrane");
        chunk.Text.Should().Be("The membrane controls transport.");
        chunk.TokenEstimate.Should().Be(9);
    }

    [Fact]
    public void Create_RejectsEmptyText_NegativeOrder_AndMissingDocument()
    {
        var content = new ChunkText(null, "text", 1);

        FluentActions.Invoking(() => Chunk.Create(Guid.NewGuid(), 0, content with { Text = " " })).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Chunk.Create(Guid.NewGuid(), -1, content)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => Chunk.Create(Guid.Empty, 0, content)).Should().Throw<ArgumentException>();
    }
}
