using StudyForge.Application.Abstractions;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.Cards;

/// <summary>Persistence port for <see cref="Card"/> and its subclasses.</summary>
public interface ICardRepository : IRepository<Card>
{
    /// <summary>Returns the cards of a deck, optionally only those in <paramref name="status"/>.</summary>
    Task<IReadOnlyList<Card>> ListByDeckAsync(Guid deckId, CardStatus? status, CancellationToken cancellationToken);

    /// <summary>Returns the cards of a deck whose ids are in <paramref name="cardIds"/>; other ids are ignored.</summary>
    Task<IReadOnlyList<Card>> ListByIdsInDeckAsync(Guid deckId, IReadOnlyCollection<Guid> cardIds, CancellationToken cancellationToken);

    /// <summary>Whether any card (in any state) was generated from the document.</summary>
    Task<bool> AnyFromDocumentAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>Counts cards per deck and status. Decks without cards are missing from the result.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<CardStatus, int>>> CountByStatusAsync(
        IReadOnlyCollection<Guid> deckIds, CancellationToken cancellationToken);
}
