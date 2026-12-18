import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import type { Deck } from '../../api/decks'
import { fetchQuizzes, quizKeys, type QuizSummary } from '../../api/quizzes'
import { formatDateTime } from '../../lib/quiz'
import { buttonClass, cardSurface } from '../../lib/ui'
import { EmptyState, ErrorState, LoadingState } from '../StatePanels'
import { QuizSetupDialog } from './QuizSetupDialog'

/** Quizzes tab of a deck: continue an open quiz, start a new one, look at earlier results. */
export function QuizzesPanel({ deck }: { deck: Deck }) {
  const [setup, setSetup] = useState(false)
  // Always fresh: the list is the way back into a quiz that was changed elsewhere.
  const quizzes = useQuery({ queryKey: quizKeys.list(deck.id), queryFn: ({ signal }) => fetchQuizzes(deck.id, signal), staleTime: 0 })

  if (quizzes.isPending) return <LoadingState label="Loading quizzes…" />
  if (quizzes.isError) return <ErrorState message="Could not load the quizzes." onRetry={() => quizzes.refetch()} />

  const open = quizzes.data.find((q) => q.status === 'InProgress')
  const finished = quizzes.data.filter((q) => q !== open)
  const eligible = deck.cardCounts.New + deck.cardCounts.Learning + deck.cardCounts.Mature
  const canStart = !deck.isArchived && !open && eligible > 0
  const newQuiz = (
    <button type="button" className={buttonClass('primary')} onClick={() => setSetup(true)}>
      New quiz
    </button>
  )

  return (
    <div className="space-y-4">
      {open && (
        <section aria-label="Unfinished quiz" className={`${cardSurface} flex flex-col gap-3 border-indigo-300 px-4 py-4 sm:flex-row sm:items-center sm:justify-between dark:border-indigo-500/50`}>
          <div>
            <p className="font-semibold">You have an unfinished quiz</p>
            <p className="text-sm text-slate-600 dark:text-slate-400">
              {open.questionCount} {open.questionCount === 1 ? 'question' : 'questions'} · finish it before {formatDateTime(open.expiresAt)}
            </p>
          </div>
          <Link to={`/quizzes/${open.id}`} className={buttonClass('primary')}>
            Continue
          </Link>
        </section>
      )}

      {canStart && finished.length > 0 && <div className="flex justify-end">{newQuiz}</div>}

      {finished.length > 0 ? (
        <ul aria-label="Earlier quizzes" className={`${cardSurface} divide-y divide-slate-100 dark:divide-slate-800`}>
          {finished.map((quiz) => (
            <li key={quiz.id}>
              <HistoryRow quiz={quiz} />
            </li>
          ))}
        </ul>
      ) : (
        !open && (
          <EmptyState
            title="No quizzes yet"
            text={
              deck.isArchived
                ? 'Restore the deck to take a quiz.'
                : eligible === 0
                  ? 'A quiz needs accepted cards. Add a card or accept drafts first.'
                  : 'Test yourself on the cards of this deck. Your answers are checked when you submit.'
            }
            action={canStart && newQuiz}
          />
        )
      )}

      {canStart && setup && <QuizSetupDialog deckId={deck.id} onClose={() => setSetup(false)} />}
    </div>
  )
}

function HistoryRow({ quiz }: { quiz: QuizSummary }) {
  const when = formatDateTime(quiz.finishedAt)
  if (quiz.status !== 'Graded') {
    return (
      <p className="flex items-center justify-between gap-3 px-4 py-3 text-sm text-slate-500 dark:text-slate-400">
        <span>{when}</span>
        <span>Not finished</span>
      </p>
    )
  }
  return (
    <Link to={`/quizzes/${quiz.id}`} className="flex items-center justify-between gap-3 px-4 py-3 text-sm transition hover:bg-slate-50 dark:hover:bg-slate-800/60">
      <span>{when}</span>
      <span className="tabular-nums">
        {quiz.score} of {quiz.questionCount} correct · <span className="font-semibold">{quiz.percent}%</span>
      </span>
    </Link>
  )
}
