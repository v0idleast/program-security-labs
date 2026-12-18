import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { fetchOverview, statsKeys } from '../../api/stats'
import { DEFAULT_DAYS, formatPercent, plural } from '../../lib/stats'
import { buttonClass } from '../../lib/ui'
import { EmptyState, ErrorState, LoadingState } from '../StatePanels'
import { ReviewHeatmap } from './ReviewHeatmap'
import { StatTile } from './StatTile'
import { DueTile, StreakTile } from './SummaryTiles'

/** Home page of a signed-in student: what to do today and how it is going. */
export function Dashboard({ name }: { name: string }) {
  const overview = useQuery({ queryKey: statsKeys.overview(DEFAULT_DAYS, null), queryFn: ({ signal }) => fetchOverview(DEFAULT_DAYS, null, signal) })
  const stats = overview.data
  const due = stats?.due.today ?? 0

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-2xl font-bold tracking-tight break-words">Hello, {name}</h1>
          {stats && (
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
              {due > 0 ? `${plural(due, 'card')} to study today.` : 'Nothing is due right now.'}
            </p>
          )}
        </div>
        <div className="flex flex-wrap gap-2">
          {due > 0 && (
            <Link to="/review" className={buttonClass('primary')}>
              Start review
            </Link>
          )}
          <Link to="/decks" className={buttonClass(due > 0 ? 'secondary' : 'primary')}>
            Go to your decks
          </Link>
        </div>
      </div>

      {overview.isPending && <LoadingState label="Loading your progress…" />}
      {overview.isError && !stats && <ErrorState message="Could not load your progress." onRetry={() => overview.refetch()} />}
      {stats && (
        <>
          <dl className="grid gap-3 sm:grid-cols-3">
            <DueTile due={stats.due} />
            <StreakTile streak={stats.streak} />
            <StatTile
              label="Retention, last 30 days"
              value={formatPercent(stats.reviews.accuracyPercent)}
              note={stats.reviews.total > 0 ? `${stats.reviews.remembered.toLocaleString('en')} of ${plural(stats.reviews.total, 'review')} remembered` : 'No reviews in this period'}
            />
          </dl>
          {stats.hasHistory ? (
            <>
              <ReviewHeatmap />
              <Link to="/statistics" className="inline-block text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400">
                All statistics →
              </Link>
            </>
          ) : (
            <EmptyState
              title="Your progress will appear here"
              text={
                stats.cards.total > 0
                  ? 'Review your first cards to start a streak.'
                  : 'Create a deck, add cards and review them to start a streak.'
              }
            />
          )}
        </>
      )}
    </div>
  )
}
