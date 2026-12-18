import { useState } from 'react'
import type { Card, CardAction } from '../../api/cards'
import { Link } from 'react-router'
import { buttonClass, cardSurface } from '../../lib/ui'
import { KindBadge, OriginBadge, StatusBadge } from './CardBadges'
import { CardFaces } from './CardFaces'
import { CardSource } from './CardSource'

interface CardListItemProps {
  card: Card
  readOnly: boolean
  busy: boolean
  onAction: (action: CardAction) => void
  onDelete: () => void
}

/** Actions offered for each state of the card lifecycle. */
const actionsByStatus: Record<Card['status'], { action: CardAction; label: string; variant: 'primary' | 'secondary' }[]> = {
  Draft: [
    { action: 'accept', label: 'Accept', variant: 'primary' },
    { action: 'reject', label: 'Reject', variant: 'secondary' },
  ],
  New: [{ action: 'suspend', label: 'Suspend', variant: 'secondary' }],
  Learning: [{ action: 'suspend', label: 'Suspend', variant: 'secondary' }],
  Mature: [{ action: 'suspend', label: 'Suspend', variant: 'secondary' }],
  Suspended: [{ action: 'unsuspend', label: 'Unsuspend', variant: 'secondary' }],
  Rejected: [],
}

export function CardListItem({ card, readOnly, busy, onAction, onDelete }: CardListItemProps) {
  const [sourceOpen, setSourceOpen] = useState(false)
  const sourceId = `source-${card.id}`

  return (
    <article className={`${cardSurface} p-4 ${card.status === 'Rejected' || card.status === 'Suspended' ? 'opacity-75' : ''}`} aria-label={card.front}>
      <div className="flex flex-wrap items-center gap-1.5">
        <KindBadge kind={card.kind} />
        <StatusBadge status={card.status} />
        <OriginBadge card={card} />
      </div>

      <div className={sourceOpen ? 'mt-3 grid gap-3 lg:grid-cols-[3fr_2fr]' : 'mt-3'}>
        <CardFaces card={card} />
        {sourceOpen && (
          <div id={sourceId} className="min-w-0">
            <CardSource cardId={card.id} />
          </div>
        )}
      </div>

      {(!readOnly || card.chunkId) && (
        <div className="mt-4 flex flex-wrap items-center gap-2 border-t border-slate-100 pt-3 dark:border-slate-800">
          {!readOnly &&
            actionsByStatus[card.status].map(({ action, label, variant }) => (
              <button key={action} type="button" className={buttonClass(variant, 'sm')} disabled={busy} onClick={() => onAction(action)}>
                {label}
              </button>
            ))}
          {!readOnly && card.status !== 'Rejected' && (
            <Link to={`/decks/${card.deckId}/cards/${card.id}/edit`} className={buttonClass('ghost', 'sm')}>
              Edit
            </Link>
          )}
          {card.chunkId && (
            <button
              type="button"
              className={buttonClass('ghost', 'sm')}
              aria-expanded={sourceOpen}
              aria-controls={sourceId}
              onClick={() => setSourceOpen(!sourceOpen)}
            >
              {sourceOpen ? 'Hide source' : 'Show source'}
            </button>
          )}
          {!readOnly && (
            <button
              type="button"
              className={`${buttonClass('dangerGhost', 'sm')} ml-auto`}
              disabled={busy}
              onClick={onDelete}
            >
              Delete
            </button>
          )}
        </div>
      )}
    </article>
  )
}
