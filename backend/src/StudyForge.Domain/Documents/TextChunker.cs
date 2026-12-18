using System.Text;
using System.Text.RegularExpressions;

namespace StudyForge.Domain.Documents;

/// <summary>
/// Splits normalised document blocks into chunks small enough for one generation request, following
/// the document structure: a heading always starts a new chunk, a section is filled paragraph by
/// paragraph up to the token budget, and only a paragraph that alone exceeds the budget is cut, at
/// sentence ends (or, for a giant sentence, between words). Every chunk remembers its heading path.
/// </summary>
public static partial class TextChunker
{
    /// <summary>Default token budget per chunk.</summary>
    public const int DefaultMaxTokens = 1500;

    /// <summary>Smallest allowed budget, so a misconfiguration cannot explode the number of chunks.</summary>
    public const int MinMaxTokens = 100;

    /// <summary>Separator between the headings of a section path.</summary>
    public const string HeadingSeparator = " › ";

    /// <summary>Longest stored heading path; longer paths keep their end (the most specific headings).</summary>
    public const int HeadingMaxLength = 300;

    /// <summary>Splits <paramref name="blocks"/> (already normalised) into chunks in document order.</summary>
    /// <param name="blocks">Headings and paragraphs; empty blocks are ignored.</param>
    /// <param name="maxTokens">Token budget per chunk (at least <see cref="MinMaxTokens"/>).</param>
    public static IReadOnlyList<ChunkText> Split(IEnumerable<TextBlock> blocks, int maxTokens = DefaultMaxTokens)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTokens, MinMaxTokens);

        var chunks = new List<ChunkText>();
        var path = new List<TextBlock>();
        var current = new StringBuilder();
        var currentTokens = 0;

        void Flush()
        {
            if (current.Length > 0)
            {
                chunks.Add(new ChunkText(HeadingOf(path), current.ToString(), TokenEstimator.Estimate(current.ToString())));
                current.Clear();
                currentTokens = 0;
            }
        }

        foreach (var block in blocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
            {
                continue;
            }

            if (block.Kind == TextBlockKind.Heading)
            {
                Flush();
                path.RemoveAll(h => h.Level >= block.Level);
                path.Add(block);
                continue;
            }

            foreach (var piece in SplitParagraph(block.Text.Trim(), maxTokens))
            {
                var tokens = TokenEstimator.Estimate(piece);
                if (current.Length > 0 && currentTokens + tokens > maxTokens)
                {
                    Flush();
                }

                if (current.Length > 0)
                {
                    current.Append("\n\n");
                }

                current.Append(piece);
                currentTokens += tokens;
            }
        }

        Flush();
        return chunks;
    }

    private static string? HeadingOf(List<TextBlock> path)
    {
        if (path.Count == 0)
        {
            return null;
        }

        var heading = string.Join(HeadingSeparator, path.Select(h => h.Text.Trim()));
        return heading.Length <= HeadingMaxLength ? heading : "…" + heading[^(HeadingMaxLength - 1)..];
    }

    /// <summary>Returns the paragraph itself, or sentence groups (then word groups) that each fit the budget.</summary>
    private static IEnumerable<string> SplitParagraph(string paragraph, int maxTokens)
    {
        if (TokenEstimator.Estimate(paragraph) <= maxTokens)
        {
            return [paragraph];
        }

        var sentences = SentenceBoundary().Split(paragraph).SelectMany(s => TokenEstimator.Estimate(s) <= maxTokens ? [s] : SplitWords(s, maxTokens));
        return Group(sentences, " ", maxTokens);
    }

    private static IEnumerable<string> SplitWords(string sentence, int maxTokens)
    {
        // A "word" longer than the whole budget (e.g. a giant URL) is cut into pieces by characters.
        var words = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(w => TokenEstimator.Estimate(w) <= maxTokens ? [w] : w.Chunk(maxTokens * 2).Select(c => new string(c)));
        return Group(words, " ", maxTokens);
    }

    private static List<string> Group(IEnumerable<string> parts, string separator, int maxTokens)
    {
        var groups = new List<string>();
        var current = new StringBuilder();
        var tokens = 0;
        foreach (var part in parts)
        {
            var partTokens = TokenEstimator.Estimate(part);
            if (current.Length > 0 && tokens + partTokens + 1 > maxTokens)
            {
                groups.Add(current.ToString());
                current.Clear();
                tokens = 0;
            }

            if (current.Length > 0)
            {
                current.Append(separator);
                tokens++;
            }

            current.Append(part);
            tokens += partTokens;
        }

        if (current.Length > 0)
        {
            groups.Add(current.ToString());
        }

        return groups;
    }

    /// <summary>Whitespace after <c>.</c>, <c>!</c>, <c>?</c> or <c>…</c> (optionally followed by a closing quote or bracket).</summary>
    [GeneratedRegex(@"(?<=[.!?…][""»”')\]]?)\s+")]
    private static partial Regex SentenceBoundary();
}
