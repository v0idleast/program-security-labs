import { Link } from 'react-router'
import { formatDuration, gradeButtons, summarize, type SessionResult } from '../../lib/review'
import { buttonClass, cardSurface } from '../../lib/ui'

interface SessionCompleteProps {
  results: SessionResult[]
  backTo: string
  onRestart: () => void
}

/** Summary shown when the queue is finished. */
export function SessionComplete({ results, backTo, onRestart }: SessionCompleteProps) {
  const summary = summarize(results)

  return (
    <section aria-labelledby="session-done" className={`${cardSurface} mx-auto max-w-xl space-y-6 px-6 py-8 text-center`}>
      <div className="space-y-2">
        <div className="mx-auto flex size-12 items-center justify-center rounded-full bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">
          <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2.5" aria-hidden="true">
            <path d="m5 12 5 5L20 7" strokeLinecap="round" strokeLinejoin="round" />
          </svg>
        </div>
        <h1 id="session-done" className="text-2xl font-bold tracking-tight">
          Session complete
        </h1>
        <p className="text-sm text-slate-600 dark:text-slate-400">
          {summary.reviewed === 0 ? 'No cards were graded.' : `You reviewed ${summary.reviewed} ${summary.reviewed === 1 ? 'card' : 'cards'}. Each one is now scheduled for its next review.`}
        </p>
      </div>

      {summary.reviewed > 0 && (
        <dl className="grid grid-cols-3 gap-3 text-left">
          {[
            { label: 'Remembered', value: `${summary.accuracy}%` },
            { label: 'Forgotten', value: summary.again },
            { label: 'Time', value: formatDuration(summary.totalMs) },
          ].map((stat) => (
            <div key={stat.label} className="rounded-lg bg-slate-50 px-3 py-2 dark:bg-slate-800/60">
              <dt className="text-xs text-slate-500 dark:text-slate-400">{stat.label}</dt>
              <dd className="text-lg font-semibold tabular-nums">{stat.value}</dd>
            </div>
          ))}
        </dl>
      )}

      {summary.reviewed > 0 && (
        <ul aria-label="Grades given" className="flex flex-wrap justify-center gap-2 text-sm">
          {gradeButtons.map((b) => (
            <li key={b.grade} className="rounded-full bg-slate-100 px-3 py-1 tabular-nums dark:bg-slate-800">
              {b.label}: {summary.byGrade[b.grade] ?? 0}
            </li>
          ))}
        </ul>
      )}
      {summary.skipped > 0 && (
        <p className="text-xs text-slate-500 dark:text-slate-400">
          {summary.skipped} {summary.skipped === 1 ? 'card was' : 'cards were'} skipped because {summary.skipped === 1 ? 'it was' : 'they were'} already reviewed.
        </p>
      )}

      <div className="flex flex-wrap justify-center gap-2">
        <button type="button" className={buttonClass('secondary')} onClick={onRestart}>
          Check for more cards
        </button>
        <Link to={backTo} className={buttonClass('primary')}>
          Done
        </Link>
      </div>
    </section>
  )
}
