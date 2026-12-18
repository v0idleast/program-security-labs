import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { acceptDrafts, cardKeys, fetchCards, type Card, type CardAction, type CardOrigin } from '../../api/cards'
import type { Deck } from '../../api/decks'
import { usePaged } from '../../hooks/usePaged'
import { cardCounts } from '../../lib/generation'
import { buttonClass } from '../../lib/ui'
import { Pagination } from '../admin/Pagination'
import { EmptyState, ErrorState, LoadingState } from '../StatePanels'
import { CardListItem } from './CardListItem'

interface DraftsPanelProps {
  deck: Deck
  busy: boolean
  run: (job: () => Promise<unknown>) => void
  onAction: (card: Card, action: CardAction) => void
  onDelete: (card: Card) => void
  onOpenMaterials: () => void
}

const filters: { origin: CardOrigin | null; label: string }[] = [
  { origin: null, label: 'All' },
  { origin: 'Ai', label: 'AI' },
  { origin: 'Rule', label: 'Rule-based' },
]

/** "Drafts" tab: compare generated cards with their source, then accept, edit or reject them. */
export function DraftsPanel({ deck, busy, run, onAction, onDelete, onOpenMaterials }: DraftsPanelProps) {
  const [origin, setOrigin] = useState<CardOrigin | null>(null)
  const drafts = useQuery({ queryKey: cardKeys.list(deck.id, 'Draft'), queryFn: ({ signal }) => fetchCards(deck.id, 'Draft', signal) })

  const shown = (drafts.data ?? []).filter((c) => origin === null || c.origin === origin)
  const paged = usePaged(shown)

  if (drafts.isPending) return <LoadingState label="Loading drafts…" />
  if (drafts.isError) return <ErrorState message="Could not load the drafts." onRetry={() => drafts.refetch()} />
  if (drafts.data.length === 0)
    return (
      <EmptyState
        title="No drafts to review"
        text="Generate cards from a lecture on the Materials tab. They wait here until you accept, edit or reject them."
        action={
          !deck.isArchived && (
            <button type="button" className={buttonClass('primary')} onClick={onOpenMaterials}>
              Open materials
            </button>
          )
        }
      />
    )

  const count = (value: CardOrigin | null) => drafts.data.filter((c) => value === null || c.origin === value).length
  const summary = cardCounts(shown.filter((c) => c.origin === 'Ai').length, shown.filter((c) => c.origin === 'Rule').length)

  return (
    <div className="space-y-4">
      <p className="text-sm text-slate-600 dark:text-slate-400">
        Generated cards can be wrong. Check each one against its source before you accept it; only accepted cards appear in reviews.
      </p>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div role="group" aria-label="Filter by source" className="flex gap-1.5">
          {filters.map((f) => (
            <button
              key={f.label}
              type="button"
              aria-pressed={origin === f.origin}
              onClick={() => {
                setOrigin(f.origin)
                paged.setPage(1)
              }}
              className={`rounded-full border px-3 py-1 text-sm font-medium transition ${
                origin === f.origin
                  ? 'border-indigo-600 bg-indigo-600 text-white dark:border-indigo-500 dark:bg-indigo-500'
                  : 'border-slate-300 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800'
              }`}
            >
              {f.label} <span className="tabular-nums">{count(f.origin)}</span>
            </button>
          ))}
        </div>
        {!deck.isArchived && shown.length > 0 && (
          <button type="button" className={buttonClass('secondary', 'sm')} disabled={busy} onClick={() => run(() => acceptDrafts(deck.id, shown.map((c) => c.id)))}>
            Accept {summary}
          </button>
        )}
      </div>
      {shown.length === 0 && <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">No drafts from this source.</p>}
      <ul className="space-y-3" aria-label="Drafts">
        {paged.shown.map((card) => (
          <li key={card.id}>
            <CardListItem card={card} readOnly={deck.isArchived} busy={busy} onAction={(action) => onAction(card, action)} onDelete={() => onDelete(card)} />
          </li>
        ))}
      </ul>
      {paged.total > paged.pageSize && (
        <Pagination page={paged.page} pageSize={paged.pageSize} total={paged.total} noun={['draft', 'drafts']} onChange={paged.setPage} />
      )}
    </div>
  )
}
