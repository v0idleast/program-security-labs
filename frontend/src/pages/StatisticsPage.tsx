import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { deckKeys, fetchDecks } from '../api/decks'
import { fetchOverview, fetchWeakTopics, statsKeys, type DeckStats, type QuizAttempt, type StatsOverview } from '../api/stats'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { ActivityChart } from '../components/stats/ActivityChart'
import { CardStates } from '../components/stats/CardStates'
import { DataTable } from '../components/stats/DataTable'
import { QuizChart } from '../components/stats/QuizChart'
import { ReviewHeatmap } from '../components/stats/ReviewHeatmap'
import { NothingYet, StatsSection } from '../components/stats/StatsSection'
import { StatTile } from '../components/stats/StatTile'
import { DueTile, StreakTile } from '../components/stats/SummaryTiles'
import { formatDateTime } from '../lib/quiz'
import { DEFAULT_DAYS, formatPercent, formatStudyTime, periodFrom, periods, plural } from '../lib/stats'
import { buttonClass } from '../lib/ui'

const SHOWN_ATTEMPTS = 10
const textLink = 'text-indigo-600 hover:underline dark:text-indigo-400'

/** Statistics (`/statistics?days=&deck=`). */
export function StatisticsPage() {
  const [params, setParams] = useSearchParams()
  const days = periodFrom(params.get('days'))
  const deckId = params.get('deck')
  const overview = useQuery({
    queryKey: statsKeys.overview(days, deckId),
    queryFn: ({ signal }) => fetchOverview(days, deckId, signal),
    placeholderData: keepPreviousData,
  })

  const setFilter = (key: 'days' | 'deck', value: string | null) =>
    setParams(
      (old) => {
        const next = new URLSearchParams(old)
        if (value) next.set(key, value)
        else next.delete(key)
        return next
      },
      { replace: true },
    )

  const notFound = overview.error instanceof ApiError && (overview.error.status === 404 || overview.error.status === 400)
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Statistics</h1>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">How your studying is going.</p>
      </div>
      <Filters days={days} deckId={deckId} onChange={setFilter} />

      {overview.isPending && <LoadingState label="Loading statistics…" />}
      {overview.isError &&
        (notFound && deckId ? (
          <EmptyState
            title="This deck does not exist"
            text="It may have been deleted."
            action={
              <button type="button" className={buttonClass('primary')} onClick={() => setFilter('deck', null)}>
                Show all decks
              </button>
            }
          />
        ) : (
          <ErrorState message="Could not load your statistics." onRetry={() => overview.refetch()} />
        ))}
      {overview.data && !overview.isError && (
        <div aria-busy={overview.isPlaceholderData} className={`space-y-6 transition-opacity ${overview.isPlaceholderData ? 'opacity-60' : ''}`}>
          <Content stats={overview.data} days={days} deckId={deckId} />
        </div>
      )}
    </div>
  )
}

interface FiltersProps {
  days: number
  deckId: string | null
  onChange: (key: 'days' | 'deck', value: string | null) => void
}

function Filters({ days, deckId, onChange }: FiltersProps) {
  const active = useQuery({ queryKey: deckKeys.list(false), queryFn: ({ signal }) => fetchDecks(false, signal) })
  const archived = useQuery({ queryKey: deckKeys.list(true), queryFn: ({ signal }) => fetchDecks(true, signal) })
  const select =
    'w-full min-w-0 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 sm:w-56 dark:border-slate-700 dark:bg-slate-900'
  return (
    <div className="flex flex-col gap-3 sm:flex-row">
      <label className="sm:w-auto">
        <span className="sr-only">Period</span>
        <select className={select} value={days} onChange={(e) => onChange('days', e.target.value === String(DEFAULT_DAYS) ? null : e.target.value)}>
          {periods.map((p) => (
            <option key={p.days} value={p.days}>
              {p.label}
            </option>
          ))}
        </select>
      </label>
      <label className="sm:w-auto">
        <span className="sr-only">Deck</span>
        <select className={select} value={deckId ?? ''} onChange={(e) => onChange('deck', e.target.value || null)}>
          <option value="">All decks</option>
          {active.data?.map((d) => (
            <option key={d.id} value={d.id}>
              {d.title}
            </option>
          ))}
          {archived.data?.map((d) => (
            <option key={d.id} value={d.id}>
              {d.title} (archived)
            </option>
          ))}
        </select>
      </label>
    </div>
  )
}

function Content({ stats, days, deckId }: { stats: StatsOverview; days: number; deckId: string | null }) {
  if (!stats.hasHistory && stats.cards.total === 0 && !deckId) {
    return (
      <EmptyState
        title="No statistics yet"
        text="Create a deck, add cards and review them. Your progress will appear here."
        action={
          <Link to="/decks" className={buttonClass('primary')}>
            Go to your decks
          </Link>
        }
      />
    )
  }

  const { reviews, quizzes, cards } = stats
  return (
    <>
      <dl className="grid grid-cols-2 gap-3 lg:grid-cols-3">
        <DueTile due={stats.due} />
        <StreakTile streak={stats.streak} />
        <StatTile
          label="Retention"
          value={formatPercent(reviews.accuracyPercent)}
          note={reviews.total > 0 ? `${reviews.remembered.toLocaleString('en')} of ${plural(reviews.total, 'review')} remembered` : 'No reviews in this period'}
        />
        <StatTile
          label="Study time"
          value={formatStudyTime(reviews.elapsedMs)}
          note={`${plural(reviews.total, 'review')} on ${reviews.studyDays} of ${plural(stats.days.length, 'day')}`}
        />
        <StatTile label="Mastery" value={formatPercent(cards.masteryPercent)} note={`${cards.mature} of ${plural(cards.total, 'card')} mature`} />
        <StatTile
          label="Quiz accuracy"
          value={formatPercent(quizzes.accuracyPercent)}
          note={
            quizzes.completed > 0
              ? `${quizzes.correct.toLocaleString('en')} of ${plural(quizzes.questions, 'answer')} right in ${plural(quizzes.completed, 'quiz', 'quizzes')}`
              : 'No quizzes in this period'
          }
        />
      </dl>

      <StatsSection title="Reviews" hint={days > 31 ? 'Reviews per week.' : 'Reviews per day.'}>
        {reviews.total > 0 ? <ActivityChart days={stats.days} /> : <NothingYet>No reviews in this period.</NothingYet>}
      </StatsSection>

      <div className="grid items-start gap-6 lg:grid-cols-2">
        <StatsSection title="Card states" hint={deckId ? 'Cards of this deck now.' : 'Cards of your active decks now.'}>
          {cards.total > 0 ? <CardStates cards={cards} /> : <NothingYet>No accepted cards yet.</NothingYet>}
        </StatsSection>
        <WeakTopics days={days} deckId={deckId} />
      </div>

      <StatsSection title="Quiz results" hint="Completed quizzes, oldest to newest.">
        {stats.quizAttempts.length > 0 ? <Quizzes attempts={stats.quizAttempts} /> : <NothingYet>No completed quizzes in this period.</NothingYet>}
      </StatsSection>

      <ReviewHeatmap deckId={deckId} />
      {!deckId && stats.decks.length > 0 && <Decks decks={stats.decks} />}
    </>
  )
}

function Quizzes({ attempts }: { attempts: QuizAttempt[] }) {
  const newest = attempts.toReversed().slice(0, SHOWN_ATTEMPTS)
  return (
    <div className="space-y-4">
      {attempts.length > 1 && <QuizChart attempts={attempts} />}
      <DataTable
        caption="Newest quiz results"
        head={['Quiz', 'Finished', 'Right', 'Result']}
        rows={newest.map((a) => ({
          key: a.id,
          cells: [
            <Link key="quiz" to={`/quizzes/${a.id}`} className={textLink}>
              {a.deckTitle ?? 'Deleted deck'}
            </Link>,
            formatDateTime(a.finishedAt),
            `${a.score} of ${a.questionCount}`,
            `${a.percent}%`,
          ],
        }))}
      />
      {attempts.length > SHOWN_ATTEMPTS && (
        <p className="text-xs text-slate-500 dark:text-slate-400">
          The newest {SHOWN_ATTEMPTS} of {attempts.length} quizzes. Older ones are on the Quizzes tab of each deck.
        </p>
      )}
    </div>
  )
}

function WeakTopics({ days, deckId }: { days: number; deckId: string | null }) {
  const topics = useQuery({ queryKey: statsKeys.weakTopics(days, deckId), queryFn: ({ signal }) => fetchWeakTopics(days, deckId, signal) })
  return (
    <StatsSection title="Weakest topics" hint="Lecture sections and deck tags with an average grade below 4 (Good).">
      {topics.isPending && <LoadingState label="Loading topics…" />}
      {topics.isError && <ErrorState message="Could not load the topics." onRetry={() => topics.refetch()} />}
      {topics.data?.length === 0 && <NothingYet>No weak topics found. A topic needs at least 3 reviews in this period.</NothingYet>}
      {topics.data && topics.data.length > 0 && (
        <DataTable
          caption="Weakest topics"
          head={['Topic', 'Reviews', 'Average grade']}
          rows={topics.data.map((t) => ({
            key: `${t.kind}-${t.deckId}-${t.name}`,
            cells: [
              t.kind === 'Tag' ? (
                `#${t.name}`
              ) : (
                <div key="topic">
                  {t.name}
                  <Link to={`/decks/${t.deckId}`} className={`block text-xs ${textLink}`}>
                    {t.deckTitle}
                  </Link>
                </div>
              ),
              t.reviews,
              t.averageGrade.toFixed(1),
            ],
          }))}
        />
      )}
    </StatsSection>
  )
}

function Decks({ decks }: { decks: DeckStats[] }) {
  return (
    <StatsSection title="Decks" hint="Cards now; reviews and quizzes in the chosen period.">
      <DataTable
        caption="Statistics per deck"
        head={['Deck', 'Cards', 'Mastery', 'Reviews', 'Retention', 'Quizzes', 'Quiz accuracy']}
        rows={decks.map((d) => ({
          key: d.id,
          cells: [
            <span key="deck">
              <Link to={`/decks/${d.id}`} className={textLink}>
                {d.title}
              </Link>
              {d.isArchived && <span className="text-xs text-slate-500 dark:text-slate-400"> archived</span>}
            </span>,
            d.cards.total,
            formatPercent(d.cards.masteryPercent),
            d.reviews,
            formatPercent(d.accuracyPercent),
            d.quizzes,
            formatPercent(d.quizAccuracyPercent),
          ],
        }))}
      />
    </StatsSection>
  )
}
