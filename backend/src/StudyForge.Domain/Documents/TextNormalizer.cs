using System.Text;
using System.Text.RegularExpressions;

namespace StudyForge.Domain.Documents;

/// <summary>
/// Cleans extracted text so that the same words always look the same, whatever the source format:
/// Unicode NFC (so a Ukrainian "й" or "ї" is one character), no invisible or control characters,
/// ordinary spaces, typographic ligatures split, Latin look-alike letters inside Cyrillic words
/// repaired, and lines of one paragraph joined into one line.
/// </summary>
public static partial class TextNormalizer
{
    private static readonly Dictionary<char, string> Ligatures = new()
    {
        ['\uFB00'] = "ff",
        ['\uFB01'] = "fi",
        ['\uFB02'] = "fl",
        ['\uFB03'] = "ffi",
        ['\uFB04'] = "ffl",
        ['\uFB05'] = "st",
        ['\uFB06'] = "st",
    };

    /// <summary>
    /// Latin letters that look like Cyrillic ones. PDF fonts often map such shared glyphs to the Latin
    /// code point (e.g. "\u0138" U+0138 instead of "к"), which breaks search and word matching.
    /// </summary>
    private static readonly Dictionary<char, char> CyrillicLookAlikes = new()
    {
        ['a'] = 'а', ['c'] = 'с', ['e'] = 'е', ['i'] = 'і', ['o'] = 'о', ['p'] = 'р', ['x'] = 'х', ['y'] = 'у',
        ['\u0138'] = 'к', ['\u0131'] = 'і',
        ['A'] = 'А', ['B'] = 'В', ['C'] = 'С', ['E'] = 'Е', ['H'] = 'Н', ['I'] = 'І', ['K'] = 'К', ['M'] = 'М',
        ['O'] = 'О', ['P'] = 'Р', ['T'] = 'Т', ['X'] = 'Х',
    };

    /// <summary>Normalises the text of a block; returns the same kind and level with clean text (possibly empty).</summary>
    public static TextBlock Normalize(TextBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var text = block.Kind == TextBlockKind.Heading
            ? CollapseSpaces(NormalizeCharacters(block.Text).Replace('\n', ' '))
            : NormalizeParagraph(block.Text);
        return block with { Text = text };
    }

    /// <summary>
    /// Normalises characters and joins the lines of one paragraph. A line break becomes a space;
    /// a word hyphenated across lines (<c>exam-</c> / <c>ple</c>) is joined; list items keep their own lines.
    /// (A compound word broken right after its hyphen, such as <c>well-</c> / <c>known</c>, loses the hyphen — an accepted trade-off.)
    /// </summary>
    public static string NormalizeParagraph(string text)
    {
        var lines = NormalizeCharacters(text)
            .Split('\n')
            .Select(CollapseSpaces)
            .Where(line => line.Length > 0)
            .ToList();
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        var result = new StringBuilder(lines[0]);
        foreach (var line in lines.Skip(1))
        {
            if (ListItemStart().IsMatch(line))
            {
                result.Append('\n').Append(line);
            }
            else if (EndsWithWordHyphen(result))
            {
                // "exam-" + "ple" was hyphenated by the line break; "COVID-" + "19" is a real hyphen.
                if (char.IsLower(line[0]))
                {
                    result.Length--;
                }

                result.Append(line);
            }
            else
            {
                result.Append(' ').Append(line);
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Character-level clean-up: line endings → <c>\n</c>, NFC composition, ligatures split, no-break and
    /// other Unicode spaces → space, tabs → space, soft hyphens, zero-width and control characters removed.
    /// </summary>
    public static string NormalizeCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var composed = text.Replace("\r\n", "\n").Replace('\r', '\n').Normalize(NormalizationForm.FormC);
        var result = new StringBuilder(composed.Length);
        foreach (var c in composed)
        {
            if (c == '\n')
            {
                result.Append(c);
            }
            else if (c == '\t' || c == '\f' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.SpaceSeparator)
            {
                result.Append(' ');
            }
            else if (Ligatures.TryGetValue(c, out var replacement))
            {
                result.Append(replacement);
            }
            else if (c is '\u2028' or '\u2029')
            {
                result.Append('\n');
            }
            else if (!IsInvisible(c))
            {
                result.Append(c);
            }
        }

        return RepairMixedScriptWords(result.ToString());
    }

    /// <summary>
    /// In a word made of Cyrillic letters plus Latin look-alikes only ("Фун\u0138ції", "мeмбрана"), replaces
    /// the look-alikes with the Cyrillic letters. Words with other Latin letters ("iPhone-у") stay as they are.
    /// </summary>
    public static string RepairMixedScriptWords(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Word().Replace(text, match =>
        {
            var word = match.ValueSpan;
            var hasCyrillic = false;
            var hasLookAlike = false;
            foreach (var c in word)
            {
                if (IsCyrillic(c))
                {
                    hasCyrillic = true;
                }
                else if (CyrillicLookAlikes.ContainsKey(c))
                {
                    hasLookAlike = true;
                }
                else
                {
                    return match.Value;
                }
            }

            return hasCyrillic && hasLookAlike
                ? string.Concat(match.Value.Select(c => CyrillicLookAlikes.GetValueOrDefault(c, c)))
                : match.Value;
        });
    }

    private static bool IsCyrillic(char c) => c is >= '\u0400' and <= '\u04FF';

    private static bool IsInvisible(char c) =>
        char.IsControl(c) || c is '\u00AD' or '\u200B' or '\u200E' or '\u200F' or '\u2060' or '\uFEFF' or '\uFFFD';

    private static string CollapseSpaces(string line) => MultipleSpaces().Replace(line, " ").Trim();

    private static bool EndsWithWordHyphen(StringBuilder text) =>
        text.Length >= 2 && text[^1] == '-' && char.IsLetter(text[^2]);

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();

    [GeneratedRegex(" {2,}")]
    private static partial Regex MultipleSpaces();

    /// <summary>Bullets (<c>-</c>, <c>*</c>, <c>•</c>, <c>–</c>, <c>—</c>) or numbering (<c>1.</c>, <c>2)</c>, <c>a)</c>) followed by a space.</summary>
    [GeneratedRegex(@"^([-*•–—▪◦]|\d{1,3}[.)]|\p{L}\))\s")]
    private static partial Regex ListItemStart();
}
