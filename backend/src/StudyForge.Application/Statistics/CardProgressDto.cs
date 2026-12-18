using StudyForge.Domain.Cards;
using StudyForge.Domain.Statistics;

namespace StudyForge.Application.Statistics;

/// <summary>Accepted cards by learning state. Drafts and rejected cards are never counted.</summary>
/// <param name="New">Never reviewed.</param>
/// <param name="Learning">Reviewed, interval under 21 days.</param>
/// <param name="Mature">Interval of 21 days or more: mastered.</param>
/// <param name="Total">New + Learning + Mature.</param>
/// <param name="Suspended">Paused cards, not part of the total.</param>
/// <param name="MasteryPercent">Share of Mature cards in the total; <c>null</c> without cards.</param>
public sealed record CardProgressDto(int New, int Learning, int Mature, int Total, int Suspended, int? MasteryPercent)
{
    /// <summary>Sums the counts of one or more decks.</summary>
    public static CardProgressDto From(IEnumerable<IReadOnlyDictionary<CardStatus, int>> counts)
    {
        var byStatus = counts.SelectMany(c => c).ToLookup(p => p.Key, p => p.Value);
        int Sum(CardStatus status) => byStatus[status].Sum();
        var total = Sum(CardStatus.New) + Sum(CardStatus.Learning) + Sum(CardStatus.Mature);
        return new CardProgressDto(
            Sum(CardStatus.New),
            Sum(CardStatus.Learning),
            Sum(CardStatus.Mature),
            total,
            Sum(CardStatus.Suspended),
            Percentage.Of(Sum(CardStatus.Mature), total));
    }
}
