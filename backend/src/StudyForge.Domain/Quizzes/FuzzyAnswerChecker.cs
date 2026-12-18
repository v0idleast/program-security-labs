namespace StudyForge.Domain.Quizzes;

/// <summary>
/// For words and sentences: accepts small typing mistakes. Case, punctuation and articles are ignored; the rest must be at least
/// <see cref="RequiredPercent"/> % similar (Levenshtein), and every single word must be there, in the same order and recognisable
/// (<see cref="SimilarWords"/>), because one other word, number, sign or negation can reverse the meaning of a long sentence.
/// </summary>
/// <remarks>It compares spelling, not meaning: synonyms, abbreviations and another word order are not recognised.</remarks>
public sealed class FuzzyAnswerChecker : IAnswerChecker
{
    /// <summary>Required similarity, in percent.</summary>
    public const int RequiredPercent = 85;

    /// <summary>Words that may be missing or added, except at the end ("vitamin A").</summary>
    private static readonly HashSet<string> Fillers =
        ["a", "an", "the", "of", "is", "are", "was", "were", "that", "which", "it", "це", "є", "та", "і", "й", "що"];

    /// <inheritdoc />
    public bool IsCorrect(string given, string expected)
    {
        var answer = AnswerText.Words(given);
        var target = AnswerText.Words(expected);
        return answer.Length > 0 && target.Length > 0
            && AnswerText.Signs(given) == AnswerText.Signs(expected)
            && (answer == target
                || (AnswerText.Numbers(answer).SequenceEqual(AnswerText.Numbers(target))
                    && IsSimilar(answer, target)
                    && HaveSameWords(answer.Split(' '), target.Split(' '))));
    }

    /// <summary>Number of single-character insertions, deletions and replacements that turn one text into the other.</summary>
    public static int Distance(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        var current = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var replace = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(replace, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    // Similarity = 1 − distance / longer length. Whole numbers keep the boundary exact (no floating-point rounding).
    private static bool IsSimilar(string a, string b)
    {
        var allowed = Math.Max(a.Length, b.Length) * (100 - RequiredPercent);
        return Math.Abs(a.Length - b.Length) * 100 <= allowed && Distance(a, b) * 100 <= allowed;
    }

    /// <summary>
    /// Whether the words can be paired from start to end. <c>reached[i, j]</c> = the first i and j words fit together, by a pair of similar
    /// words, a filler on one side, or a word written in two parts ("can not").
    /// </summary>
    private static bool HaveSameWords(string[] a, string[] b)
    {
        var reached = new bool[a.Length + 1, b.Length + 1];
        reached[0, 0] = true;
        for (var i = 0; i <= a.Length; i++)
        {
            for (var j = 0; j <= b.Length; j++)
            {
                reached[i, j] = reached[i, j]
                    || (i > 0 && j > 0 && reached[i - 1, j - 1] && SimilarWords.AreSame(a[i - 1], b[j - 1]))
                    || (i > 0 && reached[i - 1, j] && i < a.Length && Fillers.Contains(a[i - 1]))
                    || (j > 0 && reached[i, j - 1] && j < b.Length && Fillers.Contains(b[j - 1]))
                    || (i > 1 && j > 0 && reached[i - 2, j - 1] && a[i - 2] + a[i - 1] == b[j - 1])
                    || (i > 0 && j > 1 && reached[i - 1, j - 2] && b[j - 2] + b[j - 1] == a[i - 1]);
            }
        }

        return reached[a.Length, b.Length];
    }
}
