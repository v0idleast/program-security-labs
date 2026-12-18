import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { ApiError } from '../../api/client'
import { abandonQuiz, quizKeys, submitQuiz, type Quiz } from '../../api/quizzes'
import { useQuizAutosave, type SaveState } from '../../hooks/useQuizAutosave'
import { formatDateTime, isAnswered, type Answers } from '../../lib/quiz'
import { buttonClass, cardSurface, errorMessage } from '../../lib/ui'
import { ConfirmDialog } from '../ConfirmDialog'
import { FormAlert } from '../forms/FormAlert'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'
import { QuizQuestionView } from './QuizQuestionView'

const saveLabels: Record<SaveState, string> = {
  idle: '',
  saving: 'Saving…',
  saved: 'Answers saved',
  failed: 'Not saved yet — will be sent with your next answer or when you submit',
}

/** A quiz in progress: one question at a time, free navigation, answers saved as the student goes. */
export function QuizRunner({ quiz }: { quiz: Quiz }) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const { id, expiresAt } = quiz.summary
  const questions = quiz.questions
  const deckId = quiz.deckId ?? '' // an open quiz always has its deck
  const backTo = `/decks/${deckId}?tab=quizzes`

  const [answers, setAnswers] = useState<Answers>(() => Object.fromEntries(questions.map((q) => [q.id, q.givenAnswers])))
  const [index, setIndex] = useState(() => Math.max(0, questions.findIndex((q) => !isAnswered(q, q.givenAnswers))))
  const [dialog, setDialog] = useState<'submit' | 'abandon' | null>(null)
  const panel = useRef<HTMLDivElement>(null)

  // "Already submitted / given up" (perhaps in another tab): load the current state, which replaces this view.
  const reloadIfClosed = (error: unknown) => {
    if (error instanceof ApiError && (error.status === 409 || error.status === 404)) {
      void queryClient.invalidateQueries({ queryKey: quizKeys.detail(id) })
    }
  }
  const autosave = useQuizAutosave(id, reloadIfClosed)

  useEffect(() => {
    // Ready to type at once; for options the question itself gets the focus, so nothing is chosen by accident.
    const target = panel.current?.querySelector<HTMLElement>('input[type="text"]') ?? panel.current
    target?.focus()
  }, [index])

  const question = questions[index]
  const answered = questions.filter((q) => isAnswered(q, answers[q.id])).length
  const isLast = index === questions.length - 1

  const goTo = (next: number) => {
    void autosave.flush()
    setIndex(next)
  }

  const submit = async () => {
    await autosave.stop()
    try {
      const result = await submitQuiz(id, questions.map((q) => ({ questionId: q.id, values: answers[q.id] ?? [] })))
      queryClient.setQueryData(quizKeys.detail(id), result)
      window.scrollTo?.(0, 0)
      void queryClient.invalidateQueries({ queryKey: quizKeys.list(deckId) })
    } catch (error) {
      reloadIfClosed(error)
      throw error
    }
  }

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <div className="space-y-2">
        <div className="flex items-center justify-between gap-3 text-sm text-slate-600 dark:text-slate-400">
          <p>
            Question <span className="font-semibold text-slate-900 tabular-nums dark:text-slate-100">{index + 1}</span> of{' '}
            <span className="tabular-nums">{questions.length}</span>
          </p>
          <p className="tabular-nums">{answered} answered</p>
        </div>
        <div
          role="progressbar"
          aria-label="Answered questions"
          aria-valuemin={0}
          aria-valuemax={questions.length}
          aria-valuenow={answered}
          className="h-1.5 overflow-hidden rounded-full bg-slate-200 dark:bg-slate-800"
        >
          <div
            className="h-full rounded-full bg-indigo-600 transition-[width] duration-300 dark:bg-indigo-400"
            style={{ width: `${(answered / questions.length) * 100}%` }}
          />
        </div>
        <nav aria-label="Questions" className="flex flex-wrap gap-1.5 pt-1">
          {questions.map((q, i) => {
            const done = isAnswered(q, answers[q.id])
            return (
              <button
                key={q.id}
                type="button"
                aria-label={`Question ${i + 1}, ${done ? 'answered' : 'not answered'}`}
                aria-current={i === index ? 'step' : undefined}
                onClick={() => goTo(i)}
                className={`size-9 rounded-lg border text-sm font-medium tabular-nums transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 ${
                  done
                    ? 'border-indigo-600 bg-indigo-600 text-white dark:border-indigo-500 dark:bg-indigo-500'
                    : 'border-slate-300 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800'
                } ${i === index ? 'ring-2 ring-indigo-400 ring-offset-2 ring-offset-slate-50 dark:ring-offset-slate-950' : ''}`}
              >
                {i + 1}
              </button>
            )
          })}
        </nav>
      </div>

      <form
        className="space-y-4"
        onSubmit={(event) => {
          event.preventDefault()
          if (isLast) setDialog('submit')
          else goTo(index + 1)
        }}
      >
        <div ref={panel} tabIndex={-1} className={`${cardSurface} px-4 py-6 outline-none sm:px-8 sm:py-8`}>
          <QuizQuestionView
            key={question.id}
            question={question}
            values={answers[question.id] ?? []}
            onChange={(values) => {
              setAnswers((a) => ({ ...a, [question.id]: values }))
              autosave.save(question.id, values)
            }}
          />
        </div>

        <div className="flex items-center justify-between gap-2">
          <button type="button" className={buttonClass('secondary')} disabled={index === 0} onClick={() => goTo(index - 1)}>
            Previous
          </button>
          <div className="flex gap-2">
            {!isLast && (
              <button type="button" className={buttonClass('ghost')} onClick={() => setDialog('submit')}>
                Finish
              </button>
            )}
            <button type="submit" className={buttonClass('primary')}>
              {isLast ? 'Finish quiz' : 'Next'}
            </button>
          </div>
        </div>
      </form>

      <p role="status" className={`min-h-4 text-xs ${autosave.state === 'failed' ? 'text-amber-700 dark:text-amber-300' : 'text-slate-500 dark:text-slate-400'}`}>
        {saveLabels[autosave.state]}
      </p>
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-500 dark:text-slate-400">
        <p>Finish before {formatDateTime(expiresAt)}</p>
        <p className="flex gap-4">
          <Link to={backTo} className="font-medium text-indigo-600 hover:underline dark:text-indigo-400">
            Continue later
          </Link>
          <button type="button" className="font-medium text-red-600 hover:underline dark:text-red-400" onClick={() => setDialog('abandon')}>
            Give up
          </button>
        </p>
      </div>

      {dialog === 'submit' && <SubmitDialog missing={questions.length - answered} onSubmit={submit} onClose={() => setDialog(null)} />}
      {dialog === 'abandon' && (
        <ConfirmDialog
          title="Give up this quiz?"
          description="It ends without a score and the right answers are not shown. To pause instead, choose “Continue later”."
          confirmLabel="Give up"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await autosave.stop()
            await abandonQuiz(id)
            await queryClient.invalidateQueries({ queryKey: quizKeys.list(deckId) })
            navigate(backTo, { replace: true })
          }}
        />
      )}
    </div>
  )
}

interface SubmitDialogProps {
  missing: number
  onSubmit: () => Promise<void>
  onClose: () => void
}

function SubmitDialog({ missing, onSubmit, onClose }: SubmitDialogProps) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const sending = useRef(false)

  async function send() {
    if (sending.current) return
    sending.current = true
    setPending(true)
    setError(null)
    try {
      await onSubmit()
    } catch (e) {
      setError(errorMessage(e, 'The quiz could not be submitted. Your answers are still here; please try again.'))
      sending.current = false
      setPending(false)
    }
  }

  return (
    <Modal
      title="Submit the quiz?"
      description={
        missing > 0
          ? `${missing} ${missing === 1 ? 'question is' : 'questions are'} not fully answered and will count as wrong.`
          : 'All questions are answered. You cannot change them after submitting.'
      }
      onClose={pending ? () => {} : onClose}
    >
      {error && <FormAlert message={error} />}
      <div className="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
          Keep working
        </button>
        <button type="button" className={buttonClass('primary')} onClick={() => void send()} disabled={pending}>
          {pending && <Spinner />}
          Submit
        </button>
      </div>
    </Modal>
  )
}
