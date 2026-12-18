import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type ReactNode } from 'react'
import { ApiError } from '../../api/client'
import type { CardKind } from '../../api/cards'
import type { StudyDocument } from '../../api/documents'
import { fetchAiStatus, generationKeys, startGeneration, type AiStatus, type RequestedGenerator } from '../../api/generation'
import { kindLabels } from '../../lib/cardForm'
import { estimateWait } from '../../lib/generation'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'
import { ErrorState, LoadingState } from '../StatePanels'

interface GenerateDialogProps {
  document: StudyDocument
  onClose: () => void
  onStarted: () => Promise<unknown>
}

const allKinds: CardKind[] = ['Basic', 'Cloze', 'MultipleChoice']

/** Asks how many and which cards to generate, and whether a language model or rules should write them. */
export function GenerateDialog({ document, onClose, onStarted }: GenerateDialogProps) {
  // Always asked anew: Ollama may have been started or stopped since the last time.
  const status = useQuery({ queryKey: generationKeys.status, queryFn: ({ signal }) => fetchAiStatus(signal), staleTime: 0, gcTime: 0 })

  return (
    <Modal title="Generate cards" description={`From “${document.fileName}”. New cards are drafts until you accept them.`} onClose={onClose}>
      {status.isPending && <LoadingState label="Checking the AI model…" />}
      {status.isError && <ErrorState message="Could not check whether AI is available." onRetry={() => status.refetch()} />}
      {status.data && (
        <GenerateForm
          status={status.data}
          document={document}
          onClose={onClose}
          onStarted={onStarted}
          onRecheck={() => status.refetch()}
          rechecking={status.isFetching}
        />
      )}
    </Modal>
  )
}

interface GenerateFormProps extends GenerateDialogProps {
  status: AiStatus
  onRecheck: () => void
  rechecking: boolean
}

function GenerateForm({ status, document, onClose, onStarted, onRecheck, rechecking }: GenerateFormProps) {
  const queryClient = useQueryClient()
  const quotaLeft = status.quota.remaining
  const aiProblem = !status.isAvailable
    ? (status.reason ?? 'AI is not available right now.')
    : quotaLeft === 0
      ? `You have used all ${status.quota.limit} AI cards for today.`
      : null

  const [count, setCount] = useState(String(Math.min(10, status.maxCardsPerJob)))
  const [kinds, setKinds] = useState<CardKind[]>(allKinds)
  const [wanted, setWanted] = useState<RequestedGenerator>('Auto')
  const [chosenModel, setChosenModel] = useState<string | null>(null)

  const generator: RequestedGenerator = aiProblem ? 'RuleBased' : wanted
  const usable = status.models.filter((m) => m.isInstalled)
  const model = usable.find((m) => m.name === chosenModel) ?? usable.find((m) => m.isDefault) ?? usable[0]
  const number = Number(count)
  const countError = Number.isInteger(number) && number >= 1 && number <= status.maxCardsPerJob ? null : `Enter a number from 1 to ${status.maxCardsPerJob}.`
  const busyElsewhere = status.activeJobId !== null

  const start = useMutation({
    mutationFn: () => startGeneration(document.id, { count: number, kinds, generator, model: generator === 'Auto' ? (model?.name ?? null) : null }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: generationKeys.status })
      await onStarted()
      onClose()
    },
  })
  const failure = start.error
    ? ((start.error instanceof ApiError ? Object.values(start.error.fieldErrors)[0] : undefined) ?? errorMessage(start.error, 'Generating could not be started. Please try again.'))
    : null

  return (
    <form
      className="space-y-5"
      onSubmit={(event) => {
        event.preventDefault()
        if (!countError && kinds.length > 0 && !start.isPending) start.mutate()
      }}
    >
      {failure && <FormAlert message={failure} />}
      {busyElsewhere && !failure && <FormAlert message="Cards are already being generated for you. Wait until that is finished, or cancel it." />}

      <fieldset className="space-y-2">
        <legend className="text-sm font-medium">Who writes the cards?</legend>
        <Choice
          name="generator"
          label={status.provider === 'Claude' ? 'AI model (cloud)' : 'AI model'}
          text={
            status.provider === 'Claude'
              ? 'A paid cloud model. The text is sent to Anthropic.'
              : 'Runs on this computer; your text is not sent anywhere. Takes a minute or more.'
          }
          checked={generator === 'Auto'}
          disabled={aiProblem !== null}
          onChange={() => setWanted('Auto')}
        >
          {aiProblem && (
            <p className="mt-1.5 text-sm text-amber-800 dark:text-amber-300">
              {aiProblem}{' '}
              {!status.isAvailable && status.provider === 'Ollama' && (
                <button type="button" className="font-medium underline" onClick={onRecheck} disabled={rechecking}>
                  {rechecking ? 'Checking…' : 'Check again'}
                </button>
              )}
            </p>
          )}
        </Choice>
        <Choice
          name="generator"
          label="Rule-based (no AI)"
          text="Finds definitions such as “X is a …” and turns them into cards. Instant, but fewer and simpler cards."
          checked={generator === 'RuleBased'}
          onChange={() => setWanted('RuleBased')}
        />
      </fieldset>

      {generator === 'Auto' && status.models.length > 1 && (
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">Model</legend>
          <div className="grid gap-2 sm:grid-cols-2">
            {status.models.map((m) => (
              <Choice
                key={m.name}
                name="model"
                label={m.label}
                text={m.isInstalled ? (m.description ?? m.name) : 'Not installed'}
                checked={model?.name === m.name}
                disabled={!m.isInstalled}
                onChange={() => setChosenModel(m.name)}
              />
            ))}
          </div>
        </fieldset>
      )}

      <fieldset className="space-y-2">
        <legend className="text-sm font-medium">Card kinds</legend>
        <div className="flex flex-wrap gap-x-4 gap-y-2">
          {allKinds.map((kind) => (
            <label key={kind} className="inline-flex items-center gap-2 text-sm">
              <input
                type="checkbox"
                className="size-4 accent-indigo-600"
                checked={kinds.includes(kind)}
                onChange={(e) => setKinds(allKinds.filter((k) => (k === kind ? e.target.checked : kinds.includes(k))))}
              />
              {kindLabels[kind]}
            </label>
          ))}
        </div>
        {kinds.length === 0 && <p className="text-sm text-red-600 dark:text-red-400">Choose at least one kind.</p>}
        {generator === 'RuleBased' && kinds.includes('MultipleChoice') && (
          <p className="text-xs text-slate-500 dark:text-slate-400">Rules cannot write multiple-choice questions; you get fill-the-gap cards instead.</p>
        )}
      </fieldset>

      <div className="space-y-1.5">
        <label htmlFor="generate-count" className="block text-sm font-medium">
          Number of cards
        </label>
        <div className="flex flex-wrap items-center gap-2">
          <input
            id="generate-count"
            type="number"
            inputMode="numeric"
            min={1}
            max={status.maxCardsPerJob}
            value={count}
            onChange={(e) => setCount(e.target.value)}
            aria-invalid={countError ? true : undefined}
            aria-describedby="generate-hint"
            className="w-24 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-900"
          />
          {[5, 10, 20].map((n) => (
            <button key={n} type="button" className={buttonClass('secondary', 'sm')} onClick={() => setCount(String(n))}>
              {n}
            </button>
          ))}
        </div>
        <p id="generate-hint" className={`text-sm ${countError ? 'text-red-600 dark:text-red-400' : 'text-slate-600 dark:text-slate-400'}`}>
          {countError ??
            (generator === 'Auto' && model ? (
              <>
                Expected wait: {estimateWait(number, model.secondsPerCardFast, model.secondsPerCardSlow)}. You can leave the page meanwhile.{' '}
                {number > quotaLeft
                  ? `Only ${quotaLeft} AI cards are left today; the rest will be rule-based.`
                  : `${quotaLeft} of ${status.quota.limit} AI cards left today.`}
              </>
            ) : (
              'Ready in a moment.'
            ))}
        </p>
      </div>

      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onClose}>
          Cancel
        </button>
        <button type="submit" className={buttonClass('primary')} disabled={start.isPending || busyElsewhere || countError !== null || kinds.length === 0}>
          {start.isPending && <Spinner />}
          {generator === 'Auto' ? 'Generate with AI' : 'Create rule-based cards'}
        </button>
      </div>
    </form>
  )
}

interface ChoiceProps {
  name: string
  label: string
  text: string
  checked: boolean
  disabled?: boolean
  onChange: () => void
  children?: ReactNode
}

function Choice({ name, label, text, checked, disabled = false, onChange, children }: ChoiceProps) {
  return (
    <div
      className={`rounded-lg border px-3 py-2.5 ${
        checked ? 'border-indigo-500 bg-indigo-50 dark:border-indigo-400 dark:bg-indigo-500/10' : 'border-slate-300 dark:border-slate-700'
      }`}
    >
      <label className={`flex items-start gap-2.5 ${disabled ? 'cursor-not-allowed' : 'cursor-pointer'}`}>
        <input type="radio" name={name} className="mt-1 size-4 shrink-0 accent-indigo-600" checked={checked} disabled={disabled} onChange={onChange} />
        <span className={`min-w-0 ${disabled ? 'opacity-60' : ''}`}>
          <span className="block text-sm font-medium">{label}</span>
          <span className="block text-sm text-slate-600 dark:text-slate-400">{text}</span>
        </span>
      </label>
      {children}
    </div>
  )
}
