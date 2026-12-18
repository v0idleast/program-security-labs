import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { fetchQuiz, quizKeys } from '../api/quizzes'
import { QuizResults } from '../components/quiz/QuizResults'
import { QuizRunner } from '../components/quiz/QuizRunner'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { buttonClass } from '../lib/ui'
import { NotFoundPage } from './NotFoundPage'

/** One quiz (`/quizzes/<id>`): answering while it is in progress, the result once it is graded. */
export function QuizPage() {
  const { quizId = '' } = useParams()
  // Not kept in the cache: coming back must show the answers saved meanwhile.
  const quiz = useQuery({
    queryKey: quizKeys.detail(quizId),
    queryFn: ({ signal }) => fetchQuiz(quizId, signal),
    staleTime: Infinity,
    gcTime: 0,
    refetchOnReconnect: false,
  })

  if (quiz.isPending) return <LoadingState label="Loading quiz…" />
  if (quiz.isError && !quiz.data) {
    if (quiz.error instanceof ApiError && quiz.error.status === 404) return <NotFoundPage />
    return <ErrorState message="Could not load this quiz." onRetry={() => quiz.refetch()} />
  }

  const { deckId, deckTitle, summary } = quiz.data
  const backTo = deckId ? `/decks/${deckId}?tab=quizzes` : '/statistics'
  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to={backTo} className="break-words text-indigo-600 hover:underline dark:text-indigo-400">
          ← {deckTitle ?? 'Statistics'}
        </Link>
      </nav>
      {summary.status === 'Graded' ? (
        <QuizResults quiz={quiz.data} />
      ) : summary.status === 'InProgress' ? (
        <>
          <h1 className="sr-only">Quiz: {deckTitle}</h1>
          <QuizRunner key={summary.id} quiz={quiz.data} />
        </>
      ) : (
        <EmptyState
          title="This quiz was not finished"
          text="It was given up or not submitted within 24 hours, so it has no score."
          action={
            <Link to={backTo} className={buttonClass('primary')}>
              Back to quizzes
            </Link>
          }
        />
      )}
    </div>
  )
}
