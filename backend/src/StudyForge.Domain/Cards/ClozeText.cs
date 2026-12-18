using System.Text.RegularExpressions;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Cards;

/// <summary>
/// Parsed cloze text. Gaps use the syntax <c>{{c1::answer}}</c> or <c>{{c1::answer::hint}}</c>;
/// several gaps may share a number. Parsing rejects texts without gaps, empty answers and stray braces.
/// </summary>
public sealed partial class ClozeText
{
    /// <summary>Placeholder shown for a gap without a hint.</summary>
    public const string GapPlaceholder = "[...]";

    private readonly string _source;

    private ClozeText(string source, IReadOnlyList<ClozeGap> gaps)
    {
        _source = source;
        Gaps = gaps;
    }

    /// <summary>The gaps in order of appearance.</summary>
    public IReadOnlyList<ClozeGap> Gaps { get; }

    /// <summary>Parses <paramref name="text"/>.</summary>
    /// <param name="text">Cloze text, e.g. <c>The capital of France is {{c1::Paris}}.</c></param>
    /// <param name="field">Field name reported in validation errors.</param>
    /// <exception cref="DomainValidationException">The text has no gaps or is malformed.</exception>
    public static ClozeText Parse(string text, string field = "text")
    {
        ArgumentNullException.ThrowIfNull(text);
        var gaps = new List<ClozeGap>();
        foreach (Match match in GapPattern().Matches(text))
        {
            var answer = match.Groups["answer"].Value.Trim();
            if (answer.Length == 0)
            {
                throw new DomainValidationException(field, "Every gap needs an answer, e.g. {{c1::Paris}}.");
            }

            var number = int.Parse(match.Groups["number"].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (number < 1)
            {
                throw new DomainValidationException(field, "Gap numbers start at c1.");
            }

            var hint = match.Groups["hint"].Success ? match.Groups["hint"].Value.Trim() : null;
            gaps.Add(new ClozeGap(number, answer, string.IsNullOrEmpty(hint) ? null : hint));
        }

        var rest = GapPattern().Replace(text, string.Empty);
        if (rest.Contains("{{", StringComparison.Ordinal) || rest.Contains("}}", StringComparison.Ordinal))
        {
            throw new DomainValidationException(field, "A gap is not closed or not written as {{c1::answer}}.");
        }

        if (gaps.Count == 0)
        {
            throw new DomainValidationException(field, "Add at least one gap, e.g. {{c1::Paris}}.");
        }

        return new ClozeText(text, gaps);
    }

    /// <summary>The question side: every gap replaced by its hint in brackets or by <see cref="GapPlaceholder"/>.</summary>
    public string RenderPrompt() =>
        Render(gap => gap.Hint is null ? GapPlaceholder : $"[{gap.Hint}]");

    /// <summary>The answer side: every gap replaced by its answer.</summary>
    public string RenderAnswer() => Render(gap => gap.Answer);

    /// <inheritdoc />
    public override string ToString() => _source;

    private string Render(Func<ClozeGap, string> replacement)
    {
        var index = 0;
        return GapPattern().Replace(_source, _ => replacement(Gaps[index++]));
    }

    // Answer and hint may not contain braces or "::" so a gap can never swallow its neighbour.
    [GeneratedRegex(@"\{\{c(?<number>\d{1,3})::(?<answer>(?:(?!::)[^{}])*)(?:::(?<hint>(?:(?!::)[^{}])*))?\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex GapPattern();
}
