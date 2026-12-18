using StudyForge.Application.Cards;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.ImportExport;

/// <summary>One card in an imported or exported file, or the reason why it could not be read.</summary>
/// <param name="Position">Where it is, e.g. "Row 5".</param>
public sealed record CardRecord(string Position)
{
    /// <summary>Why the record could not be read; the other properties are empty then.</summary>
    public string? Error { get; init; }

    /// <summary>Card content.</summary>
    public CardContent? Content { get; init; }

    /// <summary>Explanation.</summary>
    public string? Explanation { get; init; }

    /// <summary>State, one of <see cref="StatusToExport"/>.</summary>
    public string? Status { get; init; }

    /// <summary>Who made the card: Manual, Ai or Rule.</summary>
    public string? Origin { get; init; }

    /// <summary>Provider of a generated card.</summary>
    public string? Provider { get; init; }

    /// <summary>Model of an AI card.</summary>
    public string? Model { get; init; }

    /// <summary>
    /// State written to a file: learning progress is not exported, so cards being learned count as new.
    /// </summary>
    public static CardStatus StatusToExport(Card card) =>
        card.Status is CardStatus.Draft or CardStatus.Suspended ? card.Status : CardStatus.New;

    /// <summary>Creates the card through the same domain rules as a hand-written or generated one.</summary>
    /// <exception cref="DomainValidationException">The record breaks a rule.</exception>
    public Card CreateCard(Guid deckId, DateTimeOffset now)
    {
        if (Error is not null || Content is null)
        {
            throw new DomainValidationException("card", Error ?? "The card is empty.");
        }

        var origin = Parse(Origin, "origin", CardOrigin.Manual);
        var status = Parse(Status, "status", CardStatus.New);
        if (status == CardStatus.Rejected)
        {
            throw new DomainValidationException("status", "Rejected cards are not imported.");
        }

        var card = Content.CreateCard(deckId, origin, Explanation, now);
        card.MarkImported();
        EnsureReadable(card.Front, card.Back, card.Explanation, Model);
        if (card is MultipleChoiceCard choice)
        {
            EnsureReadable([.. choice.Options]);
        }

        if (origin == CardOrigin.Manual)
        {
            return Suspended(card, status, now); // a hand-written card is never a draft
        }

        if (!string.IsNullOrWhiteSpace(Provider))
        {
            var provider = Parse(Provider, "provider", GenerationProvider.RuleBased);
            if ((provider == GenerationProvider.RuleBased) != (origin == CardOrigin.Rule))
            {
                throw new DomainValidationException("provider", $"A card with origin {origin} cannot come from {provider}.");
            }

            card.SetSource(provider, Model, chunkId: null);
        }

        if (status != CardStatus.Draft)
        {
            card.Accept(now);
        }

        return Suspended(card, status, now);
    }

    private static Card Suspended(Card card, CardStatus status, DateTimeOffset now)
    {
        if (status == CardStatus.Suspended)
        {
            card.Suspend(now);
        }

        return card;
    }

    private static T Parse<T>(string? value, string field, T fallback)
        where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        // By name only: Enum.Parse would also accept any number.
        var name = Array.Find(Enum.GetNames<T>(), n => n.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is not null
            ? Enum.Parse<T>(name)
            : throw new DomainValidationException(field, $"Use one of: {string.Join(", ", Enum.GetNames<T>())}.");
    }

    private static void EnsureReadable(params string?[] texts)
    {
        if (texts.Any(t => t is not null && t.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))))
        {
            throw new DomainValidationException("card", "The text contains control characters.");
        }
    }
}
