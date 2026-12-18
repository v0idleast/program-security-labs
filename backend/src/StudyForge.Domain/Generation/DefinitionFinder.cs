using System.Text.RegularExpressions;

namespace StudyForge.Domain.Generation;

/// <summary>
/// Finds definitions in English and Ukrainian lecture text with fixed patterns: "X is a …", "X — це …",
/// "X: …", "… is called X", "… називають X". Deterministic: the same text always gives the same result.
/// It prefers missing a definition to inventing one.
/// </summary>
public static partial class DefinitionFinder
{
    private const int MaxSentenceLength = 600;
    private const int MaxTermWords = 5;

    private static readonly HashSet<string> NotATerm = new(StringComparer.OrdinalIgnoreCase)
    {
        "it", "this", "that", "these", "those", "they", "there", "he", "she", "we", "you", "i", "here", "which", "what", "who", "one",
        "such", "in", "on", "at", "by", "for", "with", "as", "if", "when", "while", "because", "since", "after", "before", "but", "and",
        "or", "so", "then", "thus", "its", "their", "our", "another", "each", "some", "most", "many", "all", "both", "other", "result",
        "example", "note", "important", "remember", "question", "answer", "task", "figure", "table", "definition",
        "це", "цей", "ця", "ці", "він", "вона", "воно", "вони", "тут", "там", "що", "який", "яка", "які", "якщо", "коли", "тому", "але",
        "і", "й", "та", "або", "у", "в", "на", "з", "із", "до", "від", "при", "для", "за", "його", "її", "їх", "інший", "інша", "інші",
        "приклад", "наприклад", "примітка", "увага", "важливо", "питання", "завдання", "рисунок", "таблиця", "визначення", "результат",
    };

    /// <summary>Definitions in the order of the text, at most one per sentence and per term.</summary>
    public static IReadOnlyList<Definition> Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<Definition>();
        var terms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var sentence in Sentences(text))
        {
            if (Match(sentence) is { } definition && OccursOnce(sentence, definition.Term) && terms.Add(definition.Term))
            {
                found.Add(definition);
            }
        }

        return found;
    }

    private static IEnumerable<string> Sentences(string text) => text
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .SelectMany(line => SentenceEnd().Split(line.TrimStart('•', '-', '*', ' ')))
        .Select(s => s.Trim())
        .Where(s => s.Length is > 15 and <= MaxSentenceLength && !s.Contains("{{", StringComparison.Ordinal) && !s.Contains("}}", StringComparison.Ordinal));

    private static Definition? Match(string sentence)
    {
        foreach (var pattern in (Regex[])[CopulaPattern(), DashPattern(), ColonPattern()])
        {
            var match = pattern.Match(sentence);
            if (match.Success && IsTerm(match.Groups["term"].Value))
            {
                return new Definition(match.Groups["term"].Value.Trim(), match.Groups["body"].Value.Trim(), sentence, match.Groups["verb"].Value == "are");
            }
        }

        var naming = NamingPattern().Match(sentence);
        return naming.Success && IsTerm(naming.Groups["term"].Value)
            ? new Definition(naming.Groups["term"].Value.Trim(), null, sentence, false)
            : null;
    }

    private static bool IsTerm(string term)
    {
        var words = term.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length is > 0 and <= MaxTermWords && words[0].Length > 1 && !NotATerm.Contains(words[0]) && term.Any(char.IsLetter);
    }

    private static bool OccursOnce(string sentence, string term)
    {
        var first = sentence.IndexOf(term, StringComparison.OrdinalIgnoreCase);
        return first >= 0 && sentence.IndexOf(term, first + 1, StringComparison.OrdinalIgnoreCase) < 0;
    }

    [GeneratedRegex(@"(?<=[.!?…])\s+(?=[\p{Lu}\p{Nd}«""(])", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();

    // "A sorting algorithm is a …", "Osmosis (…) refers to …"
    [GeneratedRegex(@"^(?:(?:The|A|An)\s+)?(?<term>[\p{L}\d][\p{L}\d'’\- ]{1,60}?)(?:\s*\([^)]{1,60}\))?\s+(?:(?<verb>is|are)\s+(?=(?:a|an|the|one of|any)\s)|(?:refers to|is defined as|means)\s+)(?<body>\S.{9,})$", RegexOptions.CultureInvariant)]
    private static partial Regex CopulaPattern();

    // "Осмос — це …", "Osmosis – the …"
    [GeneratedRegex(@"^(?:(?:The|A|An)\s+)?(?<term>\p{L}[\p{L}\d'’ʼ\- ]{1,60}?)(?:\s*\([^)]{1,60}\))?\s+[—–-]\s+(?:(?:це|is)\s+)?(?<body>\S.{9,})$", RegexOptions.CultureInvariant)]
    private static partial Regex DashPattern();

    // "Osmosis: movement of water …"
    [GeneratedRegex(@"^(?<term>\p{Lu}[\p{L}\d'’ʼ\- ]{1,40}?):\s+(?<body>\S+(?:\s+\S+){3,})$", RegexOptions.CultureInvariant)]
    private static partial Regex ColonPattern();

    // "…, called photolysis, …", "… називають осмосом."
    [GeneratedRegex(@"\b(?:called|known as|referred to as|називають|називається|називаються)\s+(?:(?:the|a|an)\s+)?(?<term>\p{L}[\p{L}\-'’ʼ]*(?:\s\p{L}[\p{L}\-'’ʼ]*){0,3}?)(?=[,.;:)(]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex NamingPattern();
}
