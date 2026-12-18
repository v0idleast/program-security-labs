import type { Deck } from '../../api/decks'
import { plural } from '../../lib/stats'

const pill = 'inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium'

/** Tells copies of shared decks and decks shared with groups apart from ordinary ones. */
export function DeckBadges({ deck }: { deck: Pick<Deck, 'isCopy' | 'sharedGroupCount'> }) {
  return (
    <>
      {deck.isCopy && (
        <span title="Your own copy of a deck from a study group" className={`${pill} border border-slate-300 text-slate-700 dark:border-slate-600 dark:text-slate-300`}>
          Copy
        </span>
      )}
      {deck.sharedGroupCount > 0 && (
        <span className={`${pill} bg-teal-100 text-teal-800 dark:bg-teal-500/15 dark:text-teal-300`}>Shared with {plural(deck.sharedGroupCount, 'group')}</span>
      )}
    </>
  )
}
