using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace StudyForge.Domain.Quizzes;

/// <summary>Puts answers into a comparable form and picks the checker that suits the expected answer.</summary>
public static partial class AnswerText
{
    private const int ProseWords = 4;

    // ' ‘ ’ ʼ ′ ` — all used as an apostrophe (Ukrainian п'ять).
    private static readonly char[] Apostrophes = ['\'', (char)0x2018, (char)0x2019, (char)0x02BC, (char)0x2032, '`'];

    // Without their apostrophe.
    private static readonly HashSet<string> Contractions =
    [
        "cant", "wont", "dont", "doesnt", "didnt", "isnt", "arent", "wasnt", "werent", "hasnt", "havent", "hadnt", "couldnt", "wouldnt", "shouldnt",
    ];

    private static readonly Dictionary<string, string> NumberWords = new string[][]
        {
            ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"],
            ["нуль", "один", "два", "три", "чотири", "пять", "шість", "сім", "вісім", "девять", "десять", "одинадцять", "дванадцять"],
        }
        .SelectMany(words => words.Select((word, number) => (word, number)))
        .ToDictionary(w => w.word, w => w.number.ToString(CultureInfo.InvariantCulture));

    private static readonly ExactAnswerChecker Exact = new();
    private static readonly FuzzyAnswerChecker Fuzzy = new();

    /// <summary>
    /// <see cref="ExactAnswerChecker"/> for a short answer with digits or symbols (<c>1945</c>, <c>F = ma</c>, <c>C++</c>),
    /// <see cref="FuzzyAnswerChecker"/> for words and sentences.
    /// </summary>
    public static IAnswerChecker CheckerFor(string expected)
    {
        var text = Clean(expected);
        var isProse = WordPattern().Count(text) >= ProseWords;
        return !isProse && text.Any(c => char.IsDigit(c) || char.IsSymbol(c) || "*/\\%&#@".Contains(c)) ? Exact : Fuzzy;
    }

    /// <summary>
    /// Lower-case words separated by single spaces: no punctuation, no leading "a", "an" or "the". Spellings of the same thing that need no
    /// understanding become equal: "don't" = "do not", "D.N.A." = "DNA", "seven" = "7", "%" = "percent".
    /// </summary>
    internal static string Words(string text)
    {
        var builder = new StringBuilder();
        foreach (var c in Initials().Replace(Clean(text), m => m.Value.Replace(".", string.Empty, StringComparison.Ordinal)))
        {
            if (!Apostrophes.Contains(c))
            {
                builder.Append(c == '%' ? " percent " : char.IsLetterOrDigit(c) ? c.ToString() : " ");
            }
        }

        var words = builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).SelectMany(Spelled).ToArray();
        return string.Join(' ', words.Length > 1 && words[0] is "a" or "an" or "the" ? words[1..] : words);
    }

    /// <summary>Signs that change the meaning of a sentence, in order: comparisons, operators and the minus of a negative number.</summary>
    internal static string Signs(string text) => string.Concat(SignPattern().Matches(Clean(text)).Select(m => m.Value));

    /// <summary>Lower-case text without spaces and final full stop; symbols are kept.</summary>
    internal static string Compact(string text)
    {
        var builder = new StringBuilder();
        foreach (var c in Clean(text).Where(c => !char.IsWhiteSpace(c)))
        {
            builder.Append(Apostrophes.Contains(c) ? '\'' : c);
        }

        var compact = DecimalComma().Replace(builder.ToString(), ".").TrimEnd('.');
        return NumberWords.GetValueOrDefault(compact.Replace("'", string.Empty, StringComparison.Ordinal)) ?? compact;
    }

    /// <summary>The numbers in a text, in order.</summary>
    internal static IEnumerable<string> Numbers(string text) => NumberPattern().Matches(text).Select(m => m.Value);

    private static IEnumerable<string> Spelled(string word)
    {
        if (Contractions.Contains(word))
        {
            return [word switch { "cant" => "can", "wont" => "will", _ => word[..^2] }, "not"];
        }

        return word == "cannot" ? ["can", "not"] : [NumberWords.GetValueOrDefault(word) ?? word];
    }

    private static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormKC).ToLowerInvariant())
        {
            switch (CharUnicodeInfo.GetUnicodeCategory(c))
            {
                case UnicodeCategory.NonSpacingMark or UnicodeCategory.Format: // stress marks, invisible characters
                    break;
                case UnicodeCategory.DashPunctuation:
                    builder.Append('-');
                    break;
                default:
                    builder.Append(c == (char)0x2212 ? '-' : c); // minus sign
                    break;
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"\p{L}{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();

    [GeneratedRegex(@"(?<!\p{L})\p{L}(\.\p{L})+(?!\p{L})\.?", RegexOptions.CultureInvariant)]
    private static partial Regex Initials();

    [GeneratedRegex(@"[<>=+±≤≥≠×÷]|(?<![\p{L}\p{N}])-(?=[0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex SignPattern();

    [GeneratedRegex("[0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();

    [GeneratedRegex("(?<=[0-9]),(?=[0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex DecimalComma();
}
