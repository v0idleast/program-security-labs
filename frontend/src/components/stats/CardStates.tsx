import type { CardProgress } from '../../api/stats'
import { plural } from '../../lib/stats'

/** Learning states of the accepted cards as one segmented bar with a legend of counts. */
export function CardStates({ cards }: { cards: CardProgress }) {
  const parts = [
    { label: 'New', hint: 'not reviewed yet', count: cards.new, color: 'var(--state-new)' },
    { label: 'Learning', hint: 'interval under 21 days', count: cards.learning, color: 'var(--state-learning)' },
    { label: 'Mature', hint: 'interval of 21 days or more', count: cards.mature, color: 'var(--state-mature)' },
  ]
  return (
    <div className="space-y-4">
      <div className="flex h-2 gap-0.5" aria-hidden="true">
        {parts
          .filter((p) => p.count > 0)
          .map((p) => (
            <div key={p.label} className="min-w-1 first:rounded-l-full last:rounded-r-full" style={{ flexGrow: p.count, flexBasis: 0, background: p.color }} />
          ))}
      </div>
      <ul aria-label="Cards by learning state" className="space-y-2 text-sm">
        {parts.map((p) => (
          <li key={p.label} className="flex items-baseline gap-2">
            <span className="size-2.5 shrink-0 rounded-sm" style={{ background: p.color }} aria-hidden="true" />
            <span>
              {p.label} <span className="text-xs text-slate-500 dark:text-slate-400">{p.hint}</span>
            </span>
            <span className="ml-auto font-medium tabular-nums">{p.count}</span>
          </li>
        ))}
      </ul>
      {cards.suspended > 0 && (
        <p className="text-xs text-slate-500 dark:text-slate-400">{plural(cards.suspended, 'suspended card')} not included.</p>
      )}
    </div>
  )
}
