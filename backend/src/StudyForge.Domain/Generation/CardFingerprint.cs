using System.Text.RegularExpressions;
using StudyForge.Domain.Cards;

namespace StudyForge.Domain.Generation;

/// <summary>
/// Recognises exact and near duplicates of a card, across card kinds: "Where does photosynthesis take place? —
/// In chloroplasts" and "Photosynthesis takes place in [...]" ask for the same fact.
/// </summary>
public sealed partial class CardFingerprint
{
    private const double SameText = 0.8;
    private const double SameFact = 0.6;
    private const double SameAnswer = 0.6;

    private readonly string _front;
    private readonly WordSet _all;
    private readonly WordSet _answer;

    private CardFingerprint(string front, string all, string answer)
    {
        _front = Normalize(front);
        _all = WordSet.Of(all);
        _answer = WordSet.Of(answer);
    }

    /// <summary>Fingerprint of a card.</summary>
    public static CardFingerprint Of(Card card)
    {
        ArgumentNullException.ThrowIfNull(card);
        return card is ClozeCard cloze
            ? new CardFingerprint(cloze.Front, cloze.Back, string.Join(' ', cloze.Gaps.Select(g => g.Answer)))
            : new CardFingerprint(card.Front, $"{card.Front} {card.Back}", card.Back);
    }

    /// <summary>Whether both cards ask for the same fact.</summary>
    public bool IsDuplicateOf(CardFingerprint other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (_front == other._front)
        {
            return true;
        }

        if (!_all.Numbers.ToHashSet().SetEquals(other._all.Numbers))
        {
            return false;
        }

        var sameAnswer = _answer.Count > 0 && _answer.SimilarityTo(other._answer) >= SameAnswer;
        return _all.SimilarityTo(other._all) >= (sameAnswer ? SameFact : SameText);
    }

    private static string Normalize(string text) => NonWord().Replace(text.ToLowerInvariant(), " ").Trim();

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonWord();
}
