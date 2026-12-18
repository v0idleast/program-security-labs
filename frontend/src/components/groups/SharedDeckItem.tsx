import { Link } from 'react-router'
import type { SharedDeck } from '../../api/groups'
import { plural } from '../../lib/stats'
import { buttonClass, cardSurface } from '../../lib/ui'

interface SharedDeckItemProps {
  groupId: string
  deck: SharedDeck
  /** The viewer owns the deck or the group. */
  canUnshare: boolean
  busy: boolean
  onCopy: () => void
  onUnshare: () => void
}

export function SharedDeckItem({ groupId, deck, canUnshare, busy, onCopy, onUnshare }: SharedDeckItemProps) {
  // Owners work on the deck itself; everybody else gets the read-only view.
  const link = deck.isMine ? `/decks/${deck.deckId}` : `/groups/${groupId}/decks/${deck.deckId}`

  return (
    <article aria-label={deck.title} className={`${cardSurface} flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between`}>
      <div className="min-w-0 space-y-1">
        <h3 className="font-semibold break-words">
          <Link to={link} className="hover:text-indigo-700 hover:underline dark:hover:text-indigo-300">
            {deck.title}
          </Link>
        </h3>
        <p className="text-sm break-words text-slate-600 dark:text-slate-400">
          {deck.isMine ? 'Your deck' : `Shared by ${deck.ownerName}`} · {plural(deck.cardCount, 'card')}
          {deck.subject && ` · ${deck.subject}`}
        </p>
        {deck.isHidden && (
          <p className="text-sm text-amber-700 dark:text-amber-400">Archived, so other members cannot see it. Restore the deck to show it again.</p>
        )}
      </div>
      <div className="flex shrink-0 flex-wrap gap-2">
        {!deck.isMine && (
          <Link to={link} className={buttonClass('secondary', 'sm')} aria-label={`View ${deck.title}`}>
            View
          </Link>
        )}
        {!deck.isMine &&
          (deck.myCopyId ? (
            <Link to={`/decks/${deck.myCopyId}`} className={buttonClass('secondary', 'sm')} aria-label={`Open my copy of ${deck.title}`}>
              Open my copy
            </Link>
          ) : (
            <button type="button" className={buttonClass('primary', 'sm')} disabled={busy || deck.cardCount === 0} onClick={onCopy}>
              Copy to my decks
            </button>
          ))}
        {canUnshare && (
          <button
            type="button"
            className={buttonClass('dangerGhost', 'sm')}
            disabled={busy}
            onClick={onUnshare}
          >
            Stop sharing
          </button>
        )}
      </div>
    </article>
  )
}
