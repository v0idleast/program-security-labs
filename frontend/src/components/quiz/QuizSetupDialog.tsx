import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import { cardKeys, fetchCards, type CardKind } from '../../api/cards'
import { ApiError } from '../../api/client'
import { quizLimits, startQuiz } from '../../api/quizzes'
import { countEligible, questionLabels, typedAnswerRules } from '../../lib/quiz'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'
import { ErrorState, LoadingState } from '../StatePanels'

const allKinds: CardKind[] = ['Basic', 'Cloze', 'MultipleChoice']

/** Chooses the number and kinds of questions, then starts the quiz. */
export function QuizSetupDialog({ deckId, onClose }: { deckId: string; onClose: () => void }) {
  const cards = useQuery({ queryKey: cardKeys.list(deckId, null), queryFn: ({ signal }) => fetchCards(deckId, null, signal) })

  return (
    <Modal title="New quiz" description="Questions are picked at random; cards you find hard come up more often. Your review schedule does not change." onClose={onClose}>
      {cards.isPending && <LoadingState label="Counting cards…" />}
      {cards.isError && <ErrorState message="Could not load the cards." onRetry={() => cards.refetch()} />}
      {cards.data && <SetupForm deckId={deckId} available={countEligible(cards.data)} onClose={onClose} />}
    </Modal>
  )
}

function SetupForm({ deckId, available, onClose }: { deckId: string; available: Record<CardKind, number>; onClose: () => void }) {
  const navigate = useNavigate()
  const [kinds, setKinds] = useState<CardKind[]>(allKinds.filter((k) => available[k] > 0))
  const [chosenCount, setChosenCount] = useState<string | null>(null)

  const total = kinds.reduce((sum, k) => sum + available[k], 0)
  const max = Math.min(total, quizLimits.questions)
  const count = chosenCount ?? String(Math.min(10, max)) // follows the kinds until the student chooses
  const number = Number(count)
  const problem =
    total === 0
      ? 'No accepted cards of these kinds. Add cards or accept drafts first.'
      : Number.isInteger(number) && number >= 1 && number <= max
        ? null
        : `Enter a number from 1 to ${max}.`

  const start = useMutation({
    mutationFn: () => startQuiz(deckId, number, kinds),
    onSuccess: (quiz) => navigate(`/quizzes/${quiz.summary.id}`),
  })
  const failure = start.error
    ? ((start.error instanceof ApiError ? Object.values(start.error.fieldErrors)[0] : undefined) ?? errorMessage(start.error, 'The quiz could not be started. Please try again.'))
    : null

  return (
    <form
      className="space-y-5"
      onSubmit={(event) => {
        event.preventDefault()
        if (!problem && !start.isPending) start.mutate()
      }}
    >
      {failure && <FormAlert message={failure} />}

      <fieldset className="space-y-2">
        <legend className="text-sm font-medium">Kinds of questions</legend>
        {allKinds.map((kind) => (
          <label key={kind} className={`flex items-center gap-2 text-sm ${available[kind] === 0 ? 'opacity-60' : ''}`}>
            <input
              type="checkbox"
              className="size-4 accent-indigo-600"
              checked={kinds.includes(kind)}
              disabled={available[kind] === 0}
              onChange={(e) => setKinds(allKinds.filter((k) => (k === kind ? e.target.checked : kinds.includes(k))))}
            />
            {questionLabels[kind]}{' '}
            <span className="text-slate-500 tabular-nums dark:text-slate-400">
              ({available[kind]} {available[kind] === 1 ? 'card' : 'cards'})
            </span>
          </label>
        ))}
      </fieldset>

      {kinds.some((k) => k !== 'MultipleChoice') && <p className="text-sm text-slate-600 dark:text-slate-400">{typedAnswerRules}</p>}

      <div className="space-y-1.5">
        <label htmlFor="quiz-count" className="block text-sm font-medium">
          Number of questions
        </label>
        <div className="flex flex-wrap items-center gap-2">
          <input
            id="quiz-count"
            type="number"
            inputMode="numeric"
            min={1}
            max={max}
            value={count}
            onChange={(e) => setChosenCount(e.target.value)}
            aria-invalid={problem ? true : undefined}
            aria-describedby="quiz-count-hint"
            className="w-24 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-900"
          />
          {[5, 10, 20]
            .filter((n) => n < max)
            .map((n) => (
              <button key={n} type="button" className={buttonClass('secondary', 'sm')} onClick={() => setChosenCount(String(n))}>
                {n}
              </button>
            ))}
          {max > 0 && (
            <button type="button" className={buttonClass('secondary', 'sm')} onClick={() => setChosenCount(String(max))}>
              {max === total ? 'All' : 'Most'} ({max})
            </button>
          )}
        </div>
        <p id="quiz-count-hint" className={`text-sm ${problem ? 'text-red-600 dark:text-red-400' : 'text-slate-600 dark:text-slate-400'}`}>
          {problem ?? 'You have 24 hours to finish and can take breaks.'}
        </p>
      </div>

      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onClose}>
          Cancel
        </button>
        <button type="submit" className={buttonClass('primary')} disabled={start.isPending || problem !== null}>
          {start.isPending && <Spinner />}
          Start quiz
        </button>
      </div>
    </form>
  )
}
