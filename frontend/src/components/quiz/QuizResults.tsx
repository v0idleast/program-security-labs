import { Link } from 'react-router'
import type { Quiz, QuizQuestion } from '../../api/quizzes'
import { formatDateTime, givenTexts, scoreMessage, typedAnswerRules } from '../../lib/quiz'
import { buttonClass, cardSurface } from '../../lib/ui'

/** Result of a graded quiz: the score, then every question with the student's and the right answer. */
export function QuizResults({ quiz }: { quiz: Quiz }) {
  const { score, percent, questionCount, finishedAt } = quiz.summary

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <section aria-labelledby="quiz-score" className={`${cardSurface} space-y-4 px-6 py-8 text-center`}>
        <h1 id="quiz-score" className="text-sm font-medium text-slate-600 dark:text-slate-400">
          Quiz result
        </h1>
        <p className="text-5xl font-bold tracking-tight tabular-nums">{percent}%</p>
        <p className="font-medium">
          {score} of {questionCount} correct
        </p>
        <div
          role="img"
          aria-label={`${score} correct, ${questionCount - (score ?? 0)} wrong`}
          className="h-2 overflow-hidden rounded-full bg-red-200 dark:bg-red-500/30"
        >
          <div className="h-full bg-emerald-600 dark:bg-emerald-500" style={{ width: `${percent}%` }} />
        </div>
        <p className="text-sm text-slate-600 dark:text-slate-400">
          {scoreMessage(percent ?? 0)} <span className="whitespace-nowrap">Finished {formatDateTime(finishedAt)}.</span>
        </p>
        <div className="flex flex-wrap justify-center gap-2">
          {quiz.deckId ? (
            <>
              <Link to={`/decks/${quiz.deckId}`} className={buttonClass('secondary')}>
                Back to deck
              </Link>
              <Link to={`/decks/${quiz.deckId}?tab=quizzes`} className={buttonClass('primary')}>
                All quizzes
              </Link>
            </>
          ) : (
            <Link to="/statistics" className={buttonClass('primary')}>
              Statistics
            </Link>
          )}
        </div>
      </section>

      {quiz.deckId === null && (
        <p className="text-center text-sm text-slate-600 dark:text-slate-400">The deck of this quiz was deleted, and its questions with it. Only the result is kept.</p>
      )}
      {quiz.questions.some((q) => q.result && !q.result.isCorrect && q.options.length === 0 && q.givenAnswers.length > 0) && (
        <p className="text-sm text-slate-600 dark:text-slate-400">{typedAnswerRules} Compare the marked answers yourself.</p>
      )}
      <ol aria-label="Answers" className="space-y-3">
        {quiz.questions.map((question) => (
          <li key={question.id}>
            <QuestionResult question={question} />
          </li>
        ))}
      </ol>
    </div>
  )
}

function QuestionResult({ question }: { question: QuizQuestion }) {
  if (!question.result) return null
  const { isCorrect, correctAnswers, explanation } = question.result
  const isErased = question.prompt === ''
  const given = givenTexts(question)
  const sameText = given.join('\n').toLowerCase() === correctAnswers.join('\n').toLowerCase()

  return (
    <article aria-label={`Question ${question.order}: ${isCorrect ? 'correct' : 'wrong'}`} className={`${cardSurface} space-y-3 px-4 py-4 sm:px-6`}>
      <div className="flex items-start justify-between gap-3">
        <p className="min-w-0 font-medium break-words whitespace-pre-wrap">
          <span className="text-slate-500 tabular-nums dark:text-slate-400">{question.order}.</span>{' '}
          {isErased ? <span className="font-normal text-slate-500 italic dark:text-slate-400">This card was deleted.</span> : question.prompt}
        </p>
        <span
          className={`inline-flex shrink-0 items-center rounded-full px-2 py-0.5 text-xs font-medium ${
            isCorrect ? 'bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300' : 'bg-red-100 text-red-700 dark:bg-red-500/15 dark:text-red-300'
          }`}
        >
          {isCorrect ? '✓ Correct' : '✗ Wrong'}
        </span>
      </div>
      {!isErased && (
        <dl className="grid gap-x-4 gap-y-1 text-sm sm:grid-cols-[auto_1fr]">
          <dt className="text-slate-500 dark:text-slate-400">Your answer</dt>
          <dd className={`break-words whitespace-pre-wrap ${given.length === 0 ? 'text-slate-500 italic dark:text-slate-400' : ''}`}>
            {given.length === 0 ? 'No answer' : given.map((v) => v || '—').join(', ')}
          </dd>
          {!(isCorrect && sameText) && (
            <>
              <dt className="text-slate-500 dark:text-slate-400">Right answer</dt>
              <dd className="font-medium break-words whitespace-pre-wrap text-emerald-800 dark:text-emerald-300">{correctAnswers.join(', ')}</dd>
            </>
          )}
        </dl>
      )}
      {explanation && <p className="border-t border-slate-100 pt-3 text-sm break-words text-slate-600 dark:border-slate-800 dark:text-slate-400">{explanation}</p>}
    </article>
  )
}
