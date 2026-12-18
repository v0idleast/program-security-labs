using System.Text.RegularExpressions;

namespace StudyForge.Domain.Generation;

/// <summary>
/// The distinct content words of a text, compared by their common beginning so that inflected forms match
/// ("membrane" / "membranes", "мембрана" / "мембрани"). A cheap basis for grounding and duplicate checks.
/// </summary>
public sealed partial class WordSet
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "and", "for", "are", "was", "were", "what", "which", "who", "when", "where", "how", "why", "does", "did", "has", "have",
        "had", "that", "this", "these", "those", "with", "from", "into", "its", "their", "than", "then", "can", "not", "following",
        "called", "known", "name", "term", "used", "such", "also",
        "який", "яка", "яке", "які", "якого", "якої", "яких", "якій", "якому", "яким", "якою", "як", "що", "хто", "коли", "чому", "від",
        "для", "при", "про", "під", "над", "між", "або", "його", "її", "їх", "він", "вона", "вони", "воно", "цей", "ця", "це", "ці",
        "був", "була", "були", "було", "так", "таке", "такий", "така", "такі", "називається", "називають", "називаються", "через",
    };

    private readonly HashSet<string> _words;

    private WordSet(HashSet<string> words)
    {
        _words = words;
    }

    /// <summary>Number of distinct content words.</summary>
    public int Count => _words.Count;

    /// <summary>The words that contain a digit; texts with different numbers are never duplicates.</summary>
    public IEnumerable<string> Numbers => _words.Where(w => w.Any(char.IsDigit));

    /// <summary>Extracts the content words of <paramref name="text"/>.</summary>
    public static WordSet Of(string? text)
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in WordPattern().Matches(text ?? string.Empty))
        {
            // Short words carry meaning only when they look like symbols: numbers, "O", "K", "pH".
            var isSymbol = match.Value.Any(c => char.IsDigit(c) || char.IsUpper(c));
            var word = match.Value.ToLowerInvariant().Replace('’', '\'').Replace('ʼ', '\'');
            if ((word.Length >= 3 || isSymbol) && !StopWords.Contains(word))
            {
                words.Add(word);
            }
        }

        return new WordSet(words);
    }

    /// <summary>Share (0–1) of these words that also occur in <paramref name="other"/>; 0 for an empty set.</summary>
    public double CoveredBy(WordSet other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Count == 0 ? 0 : (double)Matches(other) / Count;
    }

    /// <summary>Symmetric similarity (0–1) of two word sets.</summary>
    public double SimilarityTo(WordSet other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Count + other.Count == 0 ? 0 : (double)(Matches(other) + other.Matches(this)) / (Count + other.Count);
    }

    private static bool SameWord(string a, string b)
    {
        if (a == b)
        {
            return true;
        }

        if (a.Any(char.IsDigit) || b.Any(char.IsDigit))
        {
            return false;
        }

        var needed = Math.Max(3, (int)Math.Ceiling(0.65 * Math.Max(a.Length, b.Length)));
        return a.Length >= needed && b.Length >= needed && string.CompareOrdinal(a, 0, b, 0, needed) == 0;
    }

    private int Matches(WordSet other) => _words.Count(w => other._words.Contains(w) || other._words.Any(o => SameWord(w, o)));

    [GeneratedRegex(@"[\p{L}\p{N}]+(?:['’ʼ]\p{L}+)*", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
