import { Link } from 'react-router'
import type { GenerationJob } from '../../api/generation'
import { cardCounts, formatDuration, isActive } from '../../lib/generation'
import { buttonClass } from '../../lib/ui'
import { Spinner } from '../Spinner'

interface JobPanelProps {
  job: GenerationJob
  deckId: string
  readOnly: boolean
  cancelling: boolean
  onCancel: () => void
  onTryAgain: () => void
  onDismiss: () => void
}

const tones = {
  neutral: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300',
  success: 'bg-emerald-50 text-emerald-900 dark:bg-emerald-500/10 dark:text-emerald-200',
  warning: 'bg-amber-50 text-amber-900 dark:bg-amber-500/10 dark:text-amber-200',
  error: 'bg-red-50 text-red-700 dark:bg-red-500/10 dark:text-red-300',
}

/** Progress of a running generation, or the result of the last one until it is dismissed. */
export function JobPanel(props: JobPanelProps) {
  return isActive(props.job) ? <Progress {...props} /> : <Result {...props} />
}

function Progress({ job, readOnly, cancelling, onCancel }: JobPanelProps) {
  const done = job.aiCards + job.ruleCards
  const source = job.model ?? 'rules, no AI'
  const queued = job.status === 'Queued'
  return (
    <div className="space-y-2 rounded-lg bg-sky-50 px-3 py-2.5 text-sm text-sky-900 dark:bg-sky-500/10 dark:text-sky-200">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p role="status" className="flex items-center gap-2">
          <Spinner className="size-4" />
          {queued
            ? job.jobsAhead > 0
              ? `Waiting: ${job.jobsAhead} ${job.jobsAhead === 1 ? 'generation' : 'generations'} ahead of yours`
              : 'Starting…'
            : `${done} of ${job.requestedCount} cards · ${source}`}
        </p>
        {!readOnly && (
          <button type="button" className={buttonClass('secondary', 'sm')} disabled={cancelling} onClick={onCancel}>
            {cancelling ? 'Cancelling…' : 'Cancel generation'}
          </button>
        )}
      </div>
      <div
        role="progressbar"
        aria-label="Cards generated"
        aria-valuemin={0}
        aria-valuemax={job.requestedCount}
        aria-valuenow={done}
        className="h-2 overflow-hidden rounded-full bg-sky-200 dark:bg-sky-500/25"
      >
        <div className="h-full rounded-full bg-sky-600 transition-all dark:bg-sky-400" style={{ width: `${Math.min(100, (done / job.requestedCount) * 100)}%` }} />
      </div>
      <p className="text-xs opacity-80">
        {job.estimatedSecondsLeft ? `About ${formatDuration(job.estimatedSecondsLeft)} left. ` : ''}
        You can leave the page meanwhile.
      </p>
    </div>
  )
}

function describe(job: GenerationJob): { tone: keyof typeof tones; text: string } {
  const total = job.aiCards + job.ruleCards
  const counts = cardCounts(job.aiCards, job.ruleCards)
  if (job.status === 'Failed') return { tone: 'error', text: `${job.errorMessage ?? 'No cards were generated.'}${total > 0 ? ` ${counts} saved.` : ''}` }
  if (job.status === 'Cancelled') return { tone: 'neutral', text: total > 0 ? `Cancelled. ${counts} made before that are kept as drafts.` : 'Cancelled. No cards were made.' }

  const shortfall =
    total < job.requestedCount
      ? job.aiCards > 0
        ? ` Fewer than the ${job.requestedCount} requested: ${job.discardedCards > 0 ? `${job.discardedCards} repeated or faulty ${job.discardedCards === 1 ? 'card was' : 'cards were'} left out.` : 'the text gave no more.'}`
        : ` That is all the rules found in this text.`
      : ''
  return job.status === 'FallbackUsed'
    ? { tone: 'warning', text: `${job.fallbackReason} Rules without AI stepped in. Result: ${counts}.${shortfall}` }
    : { tone: 'success', text: `${counts} added to your drafts.${shortfall}` }
}

function Result({ job, deckId, readOnly, onTryAgain, onDismiss }: JobPanelProps) {
  const { tone, text } = describe(job)
  const offerRetry = !readOnly && (job.status === 'FallbackUsed' || job.status === 'Failed')
  return (
    <div className={`space-y-2 rounded-lg px-3 py-2.5 text-sm ${tones[tone]}`}>
      <p role={tone === 'error' ? 'alert' : 'status'}>{text}</p>
      <div className="flex flex-wrap gap-2">
        {job.aiCards + job.ruleCards > 0 && (
          <Link to={`/decks/${deckId}?tab=drafts`} className={buttonClass('secondary', 'sm')}>
            Review drafts
          </Link>
        )}
        {offerRetry && (
          <button type="button" className={buttonClass('secondary', 'sm')} onClick={onTryAgain}>
            {job.status === 'FallbackUsed' ? 'Try again with AI' : 'Try again'}
          </button>
        )}
        <button type="button" className={buttonClass('ghost', 'sm')} onClick={onDismiss}>
          Dismiss
        </button>
      </div>
    </div>
  )
}
