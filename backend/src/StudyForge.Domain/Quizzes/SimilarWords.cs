namespace StudyForge.Domain.Quizzes;

/// <summary>
/// Decides whether two different words are the same word with a typing mistake. Fixed rules only: it compares letters, knows no
/// dictionary and no synonyms, and refuses pairs whose few different letters are known to change the meaning.
/// </summary>
internal static class SimilarWords
{
    /// <summary>Shorter words must be spelled exactly: "hot"/"not", "acid"/"arid" and "DNA"/"RNA" differ by one letter.</summary>
    private const int MinLength = 5;

    /// <summary>Shortest rest of a word behind a prefix.</summary>
    private const int MinStem = 3;

    /// <summary>Prefixes that stand for opposite or different things within a group.</summary>
    private static readonly string[][] Prefixes =
    [
        ["ab", "ad"], ["af", "ef"], ["anti", "ante"], ["de", "re", "in"], ["in", "ex"], ["im", "em", "ex"], ["en", "dis"],
        ["endo", "exo", "ecto"], ["intra", "inter", "extra"], ["hyper", "hypo"], ["macro", "micro"], ["pre", "pro", "post"],
        ["homo", "hetero"], ["over", "under"], ["mono", "poly"],
        ["ендо", "екзо"], ["інтра", "інтер", "екстра"], ["гіпер", "гіпо"], ["макро", "мікро"], ["гомо", "гетеро"], ["моно", "полі"],
    ];

    /// <summary>One letter that makes another word, with the letters that follow it: lact<b>a</b>se/lact<b>o</b>se, nitr<b>a</b>te/nitr<b>i</b>te.</summary>
    private static readonly (char First, char Second, string Tail)[] Endings =
    [
        ('a', 'o', "se"), ('a', 'i', "te"), ('a', 'e', "ne"), ('b', 'c', "last"),
        ('а', 'о', "з"), ('а', 'и', "т"), ('б', 'к', "ласт"),
    ];

    /// <summary>Further pairs that only differ by a letter.</summary>
    private static readonly (string First, string Second)[] Pairs = [("neuron", "neutron"), ("нейрон", "нейтрон")];

    /// <summary>Whether <paramref name="a"/> is <paramref name="b"/>, perhaps misspelled. Both are lower-case words without punctuation.</summary>
    public static bool AreSame(string a, string b)
    {
        if (a == b)
        {
            return true;
        }

        var length = Math.Max(a.Length, b.Length);
        if (length < MinLength || a.Any(char.IsDigit) || b.Any(char.IsDigit))
        {
            return false;
        }

        var allowed = Math.Max(1, length * (100 - FuzzyAnswerChecker.RequiredPercent) / 100);
        if (Math.Abs(a.Length - b.Length) > allowed)
        {
            return false;
        }

        var distance = FuzzyAnswerChecker.Distance(a, b);
        return distance <= allowed && !HasAddedPrefix(a, b) && !HasOtherPrefix(a, b, distance) && !HasOtherEnding(a, b) && !IsKnownPair(a, b);
    }

    /// <summary>Letters added in front make another word (nitrification/denitrification); a single one only as "a-" (typical/atypical).</summary>
    private static bool HasAddedPrefix(string a, string b)
    {
        var (longer, shorter) = a.Length > b.Length ? (a, b) : (b, a);
        return longer.EndsWith(shorter, StringComparison.Ordinal) && (longer.Length - shorter.Length) switch
        {
            0 => false,
            1 => longer[0] is 'a' or 'а' && shorter[0] != longer[0], // Latin and Cyrillic; a doubled "a" is a typing mistake
            _ => true,
        };
    }

    /// <summary>
    /// Both words start with a prefix of the same group, and the rests are more alike than the whole words, so the prefix is the difference
    /// (and not a mistake elsewhere).
    /// </summary>
    private static bool HasOtherPrefix(string a, string b, int distance) => Array.Exists(Prefixes, group =>
    {
        var first = Array.Find(group, p => StartsWith(a, p));
        var second = Array.Find(group, p => StartsWith(b, p));
        return first is not null && second is not null && first != second
            && FuzzyAnswerChecker.Distance(a[first.Length..], b[second.Length..]) < distance;
    });

    private static bool StartsWith(string word, string prefix) =>
        word.Length >= prefix.Length + MinStem && word.StartsWith(prefix, StringComparison.Ordinal);

    private static bool HasOtherEnding(string a, string b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var at = 0;
        while (a[at] == b[at])
        {
            at++;
        }

        var (first, second, rest) = (a[at], b[at], a[(at + 1)..]);
        if (at < MinStem || rest != b[(at + 1)..])
        {
            return false;
        }

        // "employer"/"employee"; the other endings may be followed by a plural or case ending.
        return (rest is "" or "s" && a[at - 1] == 'e' && (first, second) is ('r', 'e') or ('e', 'r'))
            || Array.Exists(Endings, e =>
                ((first, second) == (e.First, e.Second) || (first, second) == (e.Second, e.First))
                && rest.StartsWith(e.Tail, StringComparison.Ordinal) && rest.Length <= e.Tail.Length + 2);
    }

    private static bool IsKnownPair(string a, string b) => Array.Exists(Pairs, p =>
        (a.StartsWith(p.First, StringComparison.Ordinal) && b.StartsWith(p.Second, StringComparison.Ordinal))
        || (a.StartsWith(p.Second, StringComparison.Ordinal) && b.StartsWith(p.First, StringComparison.Ordinal)));
}
