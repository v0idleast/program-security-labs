using StudyForge.Domain.Documents;

namespace StudyForge.Domain.Generation;

/// <summary>
/// Merges the neighbouring chunks of a document into passages of a useful size (a chunk ends at every heading
/// and is often only a few sentences long), and splits a chunk that would not fit the model's context.
/// </summary>
public static class PassageBuilder
{
    /// <summary>Builds the passages of a document; the result depends only on the arguments.</summary>
    /// <param name="chunks">Chunks in document order.</param>
    /// <param name="targetTokens">Chunks are merged while the passage stays within this size.</param>
    /// <param name="hardLimitTokens">No passage is larger than this.</param>
    public static IReadOnlyList<Passage> Build(IEnumerable<Chunk> chunks, int targetTokens, int hardLimitTokens)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentOutOfRangeException.ThrowIfLessThan(hardLimitTokens, TextChunker.MinMaxTokens);
        var target = Math.Min(targetTokens, hardLimitTokens);
        var passages = new List<Passage>();
        var current = new List<PassageSection>();
        foreach (var section in chunks.SelectMany(c => Sections(c, hardLimitTokens)))
        {
            if (current.Count > 0 && new Passage([.. current, section]).TokenEstimate > target)
            {
                passages.Add(new Passage([.. current]));
                current.Clear();
            }

            current.Add(section);
        }

        if (current.Count > 0)
        {
            passages.Add(new Passage([.. current]));
        }

        return passages;
    }

    private static IEnumerable<PassageSection> Sections(Chunk chunk, int hardLimitTokens)
    {
        var whole = new PassageSection(chunk.Id, chunk.Heading, chunk.Text);
        if (new Passage([whole]).TokenEstimate <= hardLimitTokens)
        {
            return [whole];
        }

        var headingTokens = chunk.Heading is null ? 0 : TokenEstimator.Estimate(chunk.Heading) + 2;
        var budget = Math.Max(TextChunker.MinMaxTokens, hardLimitTokens - headingTokens);
        var paragraphs = chunk.Text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(TextBlock.Paragraph);
        return TextChunker.Split([.. paragraphs], budget).Select(part => new PassageSection(chunk.Id, chunk.Heading, part.Text));
    }
}
