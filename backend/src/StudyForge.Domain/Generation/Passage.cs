namespace StudyForge.Domain.Generation;

/// <summary>Neighbouring sections of a document that are sent to a generator together.</summary>
public sealed class Passage
{
    /// <summary>Creates a passage from at least one section.</summary>
    public Passage(IReadOnlyList<PassageSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        if (sections.Count == 0)
        {
            throw new ArgumentException("A passage needs at least one section.", nameof(sections));
        }

        Sections = sections;
        Text = string.Join("\n\n", sections.Select(s => s.Heading is null ? s.Text : $"[{s.Heading}]\n{s.Text}"));
        TokenEstimate = Documents.TokenEstimator.Estimate(Text);
    }

    /// <summary>The sections in document order.</summary>
    public IReadOnlyList<PassageSection> Sections { get; }

    /// <summary>All sections with their headings, as shown to a generator.</summary>
    public string Text { get; }

    /// <summary>Approximate number of model tokens in <see cref="Text"/>.</summary>
    public int TokenEstimate { get; }

    /// <summary>The section that shares most words with <paramref name="cardText"/>: the source of a generated card.</summary>
    public PassageSection FindSource(string cardText)
    {
        var words = WordSet.Of(cardText);
        return Sections
            .Select(s => (Section: s, Score: words.CoveredBy(WordSet.Of($"{s.Heading} {s.Text}"))))
            .Aggregate((best, next) => next.Score > best.Score ? next : best)
            .Section;
    }
}
