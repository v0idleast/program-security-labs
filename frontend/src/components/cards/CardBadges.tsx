import type { Card, CardKind } from '../../api/cards'
import { kindLabels } from '../../lib/cardForm'
import type { CardStatus } from '../../api/decks'

const statusStyles: Record<CardStatus, string> = {
  Draft: 'bg-amber-100 text-amber-800 dark:bg-amber-500/15 dark:text-amber-300',
  New: 'bg-sky-100 text-sky-800 dark:bg-sky-500/15 dark:text-sky-300',
  Learning: 'bg-violet-100 text-violet-800 dark:bg-violet-500/15 dark:text-violet-300',
  Mature: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300',
  Suspended: 'bg-slate-200 text-slate-700 dark:bg-slate-700/60 dark:text-slate-300',
  Rejected: 'bg-red-100 text-red-700 dark:bg-red-500/15 dark:text-red-300',
}

const pill = 'inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium'

export function StatusBadge({ status }: { status: CardStatus }) {
  return <span className={`${pill} ${statusStyles[status]}`}>{status}</span>
}

export function KindBadge({ kind }: { kind: CardKind }) {
  return <span className={`${pill} border border-slate-200 text-slate-600 dark:border-slate-700 dark:text-slate-300`}>{kindLabels[kind]}</span>
}

/**
 * Who wrote a generated card: an icon and words, never colour alone. Nothing is shown for hand-written cards. What an imported file says
 * about the author is shown as a claim in neutral grey, because anybody can write it there.
 */
export function OriginBadge({ card }: { card: Pick<Card, 'origin' | 'model' | 'isImported'> }) {
  if (card.origin === 'Manual') return null
  const isAi = card.origin === 'Ai'
  const author = isAi ? `AI${card.model ? ` · ${card.model}` : ''}` : 'Rule-based · no AI'
  return (
    <span
      className={`${pill} gap-1 ${
        isAi && !card.isImported ? 'bg-indigo-100 text-indigo-800 dark:bg-indigo-500/15 dark:text-indigo-300' : 'bg-slate-200 text-slate-800 dark:bg-slate-700/60 dark:text-slate-200'
      }`}
    >
      <svg viewBox="0 0 24 24" className="size-3" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        {isAi ? <path d="M12 3l2 6 6 2-6 2-2 6-2-6-6-2 6-2z" /> : <path d="M4 6h16M4 12h10M4 18h13" />}
      </svg>
      {card.isImported ? `From a file, not verified: ${author}` : author}
    </span>
  )
}
