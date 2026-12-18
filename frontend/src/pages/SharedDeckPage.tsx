import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { fetchSharedDeck, groupKeys } from '../api/groups'
import { KindBadge, OriginBadge } from '../components/cards/CardBadges'
import { CardFaces } from '../components/cards/CardFaces'
import { FormAlert } from '../components/forms/FormAlert'
import { GroupUnavailable } from '../components/groups/GroupUnavailable'
import { Spinner } from '../components/Spinner'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { useCopyDeck } from '../hooks/useCopyDeck'
import { plural } from '../lib/stats'
import { buttonClass, cardSurface, errorMessage } from '../lib/ui'

/** Read-only view of a deck that another member shared. */
export function SharedDeckPage() {
  const { groupId = '', deckId = '' } = useParams()
  const copy = useCopyDeck()
  const shared = useQuery({
    queryKey: groupKeys.deck(groupId, deckId),
    queryFn: ({ signal }) => fetchSharedDeck(groupId, deckId, signal),
  })

  if (shared.isPending) return <LoadingState label="Loading deck…" />
  if (shared.isError) {
    return shared.error instanceof ApiError && shared.error.status === 404 ? (
      <GroupUnavailable
        title="This deck is not shared with you"
        text="Its owner stopped sharing or archived it, or you are no longer in the group. If you made a copy, it is still in your library."
        backTo="/groups"
        backLabel="My groups"
      />
    ) : (
      <ErrorState message="Could not load this deck." onRetry={() => shared.refetch()} />
    )
  }

  const { deck, cards, groupName } = shared.data
  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to={`/groups/${groupId}`} className="text-indigo-600 hover:underline dark:text-indigo-400">
          ← {groupName}
        </Link>
      </nav>

      <header className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 space-y-2">
          <h1 className="text-2xl font-bold tracking-tight break-words">{deck.title}</h1>
          <p className="text-sm text-slate-600 dark:text-slate-400">
            {deck.isMine ? 'Your deck, as members see it' : `Shared by ${deck.ownerName}`} · {plural(deck.cardCount, 'card')}
            {deck.subject && ` · ${deck.subject}`}
          </p>
          {deck.tags.length > 0 && (
            <ul className="flex flex-wrap gap-1.5" aria-label="Tags">
              {deck.tags.map((tag) => (
                <li key={tag} className="rounded-md bg-slate-100 px-1.5 py-0.5 text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                  #{tag}
                </li>
              ))}
            </ul>
          )}
        </div>
        <div className="shrink-0">
          {deck.isMine ? (
            <Link to={`/decks/${deckId}`} className={buttonClass('primary')}>
              Open my deck
            </Link>
          ) : deck.myCopyId ? (
            <Link to={`/decks/${deck.myCopyId}`} className={buttonClass('primary')}>
              Open my copy
            </Link>
          ) : (
            <button type="button" className={buttonClass('primary')} disabled={copy.isPending || cards.length === 0} onClick={() => copy.mutate(deckId)}>
              {copy.isPending && <Spinner />}
              Copy to my decks
            </button>
          )}
        </div>
      </header>

      {!deck.isMine && (
        <p className="rounded-lg border border-slate-200 bg-slate-100 px-3 py-2.5 text-sm text-slate-700 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
          {deck.myCopyId
            ? 'You study your own copy. Later changes of this deck do not reach it.'
            : 'This deck is read-only. Copy it to study: the copy is yours, with your own schedule, quizzes and statistics.'}
        </p>
      )}
      {copy.isError && <FormAlert message={errorMessage(copy.error, 'The deck could not be copied. Please try again.')} />}

      {cards.length === 0 ? (
        <EmptyState title="No cards yet" text="Cards appear here when the owner of the deck adds or accepts them." />
      ) : (
        <ul className="space-y-3">
          {cards.map((card) => (
            <li key={card.id}>
              <article className={`${cardSurface} space-y-3 p-4`} aria-label={card.front}>
                <div className="flex flex-wrap items-center gap-1.5">
                  <KindBadge kind={card.kind} />
                  <OriginBadge card={card} />
                </div>
                <CardFaces card={card} />
              </article>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
