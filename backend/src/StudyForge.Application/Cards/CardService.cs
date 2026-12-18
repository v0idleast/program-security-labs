using StudyForge.Application.Abstractions;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Quizzes;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Cards;

/// <summary>
/// Card use cases: listing, manual creation and editing, deletion and lifecycle transitions.
/// A card is visible only through a deck owned by the caller; cards of other users are reported as
/// not found. Cards of an archived deck are read-only.
/// </summary>
public sealed class CardService(
    ICardRepository cards,
    IDeckRepository decks,
    IChunkRepository chunks,
    IDocumentRepository documents,
    IQuizRepository quizzes,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Lists the cards of one of the caller's decks, newest first.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task<IReadOnlyList<CardDto>> ListAsync(Guid deckId, CardStatus? status, CancellationToken cancellationToken)
    {
        await GetOwnedDeckAsync(deckId, cancellationToken);
        var list = await cards.ListByDeckAsync(deckId, status, cancellationToken);
        return [.. list.OrderByDescending(c => c.CreatedAt).Select(CardDto.From)];
    }

    /// <summary>Returns one card of the caller.</summary>
    /// <exception cref="EntityNotFoundException">No such card of the caller.</exception>
    public async Task<CardDto> GetAsync(Guid cardId, CancellationToken cancellationToken)
    {
        var (card, _) = await GetOwnedCardAsync(cardId, cancellationToken);
        return CardDto.From(card);
    }

    /// <summary>Returns the piece of lecture text a generated card was made from.</summary>
    /// <exception cref="EntityNotFoundException">No such card of the caller, or it has no source (any more).</exception>
    public async Task<CardSourceDto> GetSourceAsync(Guid cardId, CancellationToken cancellationToken)
    {
        var (card, _) = await GetOwnedCardAsync(cardId, cancellationToken);
        var chunk = card.ChunkId is { } chunkId ? await chunks.FindByIdAsync(chunkId, cancellationToken) : null;
        var document = chunk is null ? null : await documents.FindByIdAsync(chunk.DocumentId, cancellationToken);
        return chunk is not null && document is not null
            ? new CardSourceDto(document.Id, document.FileName, chunk.Id, chunk.Order, chunk.Heading, chunk.Text)
            : throw new EntityNotFoundException("CardSource", cardId);
    }

    /// <summary>Adds a hand-written card (status <c>New</c>) to one of the caller's decks.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="DomainValidationException">The content breaks a rule.</exception>
    public async Task<CardDto> CreateAsync(CreateCardRequest request, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedDeckAsync(request.DeckId, cancellationToken);
        deck.EnsureCardsCanBeChanged();

        var card = request.Content.CreateCard(deck.Id, CardOrigin.Manual, request.Explanation, clock.UtcNow);
        cards.Add(card);
        await cards.SaveChangesAsync(cancellationToken);
        return CardDto.From(card);
    }

    /// <summary>Replaces the content of a card; its state is kept.</summary>
    /// <exception cref="EntityNotFoundException">No such card of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived or the card rejected.</exception>
    /// <exception cref="DomainValidationException">Another kind was sent, or the content breaks a rule.</exception>
    public Task<CardDto> UpdateAsync(Guid cardId, UpdateCardRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(cardId, card => request.Content.ApplyTo(card, request.Explanation, clock.UtcNow), cancellationToken);

    /// <summary>
    /// Deletes a card with its schedule and the copies of its text in finished quizzes. Review history, scores and verdicts stay: they hold
    /// no text.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such card of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    public async Task DeleteAsync(Guid cardId, CancellationToken cancellationToken)
    {
        var (card, deck) = await GetOwnedCardAsync(cardId, cancellationToken);
        deck.EnsureCardsCanBeChanged();
        cards.Remove(card);
        foreach (var quiz in await quizzes.ListFinishedWithCardAsync(card.Id, cancellationToken))
        {
            quiz.EraseDeletedCards(card.Id);
        }

        await cards.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Accepts a draft.</summary>
    public Task<CardDto> AcceptAsync(Guid cardId, CancellationToken cancellationToken) =>
        ChangeAsync(cardId, card => card.Accept(clock.UtcNow), cancellationToken);

    /// <summary>Rejects a draft.</summary>
    public Task<CardDto> RejectAsync(Guid cardId, CancellationToken cancellationToken) =>
        ChangeAsync(cardId, card => card.Reject(clock.UtcNow), cancellationToken);

    /// <summary>Excludes a card from reviews.</summary>
    public Task<CardDto> SuspendAsync(Guid cardId, CancellationToken cancellationToken) =>
        ChangeAsync(cardId, card => card.Suspend(clock.UtcNow), cancellationToken);

    /// <summary>Returns a suspended card to reviews.</summary>
    public Task<CardDto> UnsuspendAsync(Guid cardId, CancellationToken cancellationToken) =>
        ChangeAsync(cardId, card => card.Unsuspend(clock.UtcNow), cancellationToken);

    /// <summary>
    /// Accepts the given drafts of a deck (or all of its drafts). Ids of cards that are not drafts of
    /// this deck are skipped.
    /// </summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    public async Task<BulkAcceptResult> BulkAcceptAsync(BulkAcceptRequest request, CancellationToken cancellationToken)
    {
        var deck = await GetOwnedDeckAsync(request.DeckId, cancellationToken);
        deck.EnsureCardsCanBeChanged();

        var candidates = request.CardIds is null
            ? await cards.ListByDeckAsync(deck.Id, CardStatus.Draft, cancellationToken)
            : await cards.ListByIdsInDeckAsync(deck.Id, [.. request.CardIds.Distinct()], cancellationToken);
        var drafts = candidates.Where(c => c.Status == CardStatus.Draft).ToList();

        var now = clock.UtcNow;
        drafts.ForEach(card => card.Accept(now));
        await cards.SaveChangesAsync(cancellationToken);
        return new BulkAcceptResult(drafts.Count);
    }

    private Task<Deck> GetOwnedDeckAsync(Guid deckId, CancellationToken cancellationToken) =>
        DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);

    private async Task<(Card Card, Deck Deck)> GetOwnedCardAsync(Guid cardId, CancellationToken cancellationToken)
    {
        var card = await cards.FindByIdAsync(cardId, cancellationToken);
        var deck = card is null ? null : await decks.FindByIdAsync(card.DeckId, cancellationToken);
        return card is not null && deck is not null && deck.IsOwnedBy(currentUser.UserId)
            ? (card, deck)
            : throw new EntityNotFoundException(nameof(Card), cardId);
    }

    private async Task<CardDto> ChangeAsync(Guid cardId, Action<Card> change, CancellationToken cancellationToken)
    {
        var (card, deck) = await GetOwnedCardAsync(cardId, cancellationToken);
        deck.EnsureCardsCanBeChanged();
        change(card);
        await cards.SaveChangesAsync(cancellationToken);
        return CardDto.From(card);
    }
}
