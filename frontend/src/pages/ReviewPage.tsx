import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { deckKeys, fetchDeck } from '../api/decks'
import { fetchReviewQueue, reviewKeys, type ReviewQueue } from '../api/reviews'
import { ReviewSession } from '../components/review/ReviewSession'
import { ErrorState, LoadingState } from '../components/StatePanels'
import { buttonClass } from '../lib/ui'
import { NotFoundPage } from './NotFoundPage'

/**
 * Review session for all decks (`/review`) or one deck (`/review?deck=<id>`). Each session works on
 * a fresh snapshot of the queue: the query key includes the session number and is never refetched
 * in the background, so cards do not reshuffle while the student is studying.
 */
export function ReviewPage() {
  const [params] = useSearchParams()
  const deckId = params.get('deck')
  const [session, setSession] = useState(0)

  const deck = useQuery({
    queryKey: deckKeys.detail(deckId ?? ''),
    queryFn: ({ signal }) => fetchDeck(deckId ?? '', signal),
    enabled: deckId !== null,
  })
  const queue = useQuery({
    queryKey: [...reviewKeys.session(deckId), session],
    queryFn: ({ signal }) => fetchReviewQueue(deckId, signal),
    staleTime: Infinity,
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
  })

  const backTo = deckId ? `/decks/${deckId}` : '/decks'
  const title = deckId ? deck.data?.title : 'All decks'

  if (queue.isPending) return <LoadingState label="Preparing your review…" />
  if (queue.isError) {
    if (queue.error instanceof ApiError && queue.error.status === 404) return <NotFoundPage />
    return <ErrorState message="Could not load the cards to review." onRetry={() => queue.refetch()} />
  }

  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to={backTo} className="text-indigo-600 hover:underline dark:text-indigo-400">
          ← {deckId ? 'Back to deck' : 'All decks'}
        </Link>
      </nav>
      {queue.data.cards.length === 0 ? (
        <AllCaughtUp queue={queue.data} title={title} backTo={backTo} />
      ) : (
        <>
          <h1 className="sr-only">Review{title ? `: ${title}` : ''}</h1>
          <ReviewSession key={session} queue={queue.data} backTo={backTo} onRestart={() => setSession((n) => n + 1)} />
        </>
      )}
    </div>
  )
}

function AllCaughtUp({ queue, title, backTo }: { queue: ReviewQueue; title: string | undefined; backTo: string }) {
  return (
    <section className="mx-auto flex max-w-md flex-col items-center gap-3 py-12 text-center">
      <div className="flex size-12 items-center justify-center rounded-full bg-indigo-100 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300">
        <svg viewBox="0 0 24 24" className="size-6" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <circle cx="12" cy="12" r="9" />
          <path d="M12 7v5l3 2" strokeLinecap="round" />
        </svg>
      </div>
      <h1 className="text-2xl font-bold tracking-tight">All caught up!</h1>
      <p className="text-sm text-slate-600 dark:text-slate-400">
        {title ? `No cards in ${title} are due right now.` : 'No cards are due right now.'}{' '}
        {queue.newCardsLeftToday === 0
          ? `You have started today's ${queue.newCardsPerDay} new cards — more tomorrow.`
          : 'Add cards or come back when reviews are due.'}
      </p>
      <Link to={backTo} className={buttonClass('primary')}>
        {backTo === '/decks' ? 'Go to decks' : 'Back to deck'}
      </Link>
    </section>
  )
}
