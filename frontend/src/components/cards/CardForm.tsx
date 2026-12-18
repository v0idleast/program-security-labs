import { useRef, useState, type FormEvent } from 'react'
import { cardLimits, type CardContent, type CardKind } from '../../api/cards'
import { ApiError } from '../../api/client'
import { contentFromDraft, kindLabels, previewOf, validateCard, type CardDraft, type CardField } from '../../lib/cardForm'
import { wrapInGap } from '../../lib/cloze'
import { buttonClass, cardSurface } from '../../lib/ui'
import type { FieldErrors } from '../../lib/validation'
import { FormAlert } from '../forms/FormAlert'
import { TextAreaField } from '../forms/TextAreaField'
import { Spinner } from '../Spinner'

const kinds: { kind: CardKind; description: string }[] = [
  { kind: 'Basic', description: 'Question and answer' },
  { kind: 'Cloze', description: 'Fill the gap' },
  { kind: 'MultipleChoice', description: 'Pick the right option' },
]

interface CardFormProps {
  initial: CardDraft
  /** Kind cannot change when editing an existing card. */
  kindLocked: boolean
  submitLabel: string
  /** Second submit button that keeps the form open for the next card (create mode only). */
  submitAnotherLabel?: string
  onSubmit: (content: CardContent, explanation: string | null, another: boolean) => Promise<void>
  onCancel: () => void
}

/** Editor for all three card kinds with client validation, server field errors and a live preview. */
export function CardForm({ initial, kindLocked, submitLabel, submitAnotherLabel, onSubmit, onCancel }: CardFormProps) {
  const [draft, setDraft] = useState(initial)
  const [errors, setErrors] = useState<FieldErrors<CardField | 'kind'>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const [saved, setSaved] = useState(false)
  const clozeRef = useRef<HTMLTextAreaElement>(null)

  const update = (patch: Partial<CardDraft>) => {
    setDraft((d) => ({ ...d, ...patch }))
    setSaved(false)
  }
  const preview = previewOf(draft)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const submitter = (event.nativeEvent as SubmitEvent).submitter
    const another = submitter?.getAttribute('data-another') === 'true'
    const found = validateCard(draft)
    setErrors(found)
    setFormError(null)
    if (Object.keys(found).length > 0) return

    setPending(true)
    try {
      await onSubmit(contentFromDraft(draft), draft.explanation.trim() || null, another)
      if (another) {
        setDraft({ ...initial, kind: draft.kind })
        setSaved(true)
      }
    } catch (error) {
      if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        setErrors(error.fieldErrors as FieldErrors<CardField>)
      } else {
        setFormError(error instanceof ApiError && error.status < 500 ? error.message : 'Could not save the card. Please try again.')
      }
    } finally {
      setPending(false)
    }
  }

  function makeGap() {
    const el = clozeRef.current
    if (!el) return
    const result = wrapInGap(draft.text, el.selectionStart, el.selectionEnd)
    update({ text: result.text })
    requestAnimationFrame(() => {
      el.focus()
      el.setSelectionRange(result.caret, result.caret)
    })
  }

  const setOption = (index: number, value: string) => update({ options: draft.options.map((o, i) => (i === index ? value : o)) })
  const removeOption = (index: number) =>
    update({
      options: draft.options.filter((_, i) => i !== index),
      correctIndex: index === draft.correctIndex ? 0 : index < draft.correctIndex ? draft.correctIndex - 1 : draft.correctIndex,
    })

  return (
    <form noValidate onSubmit={handleSubmit} className="grid gap-6 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
      <div className="space-y-5">
        {formError && <FormAlert message={formError} />}
        {saved && (
          <p role="status" className="rounded-lg bg-emerald-50 px-3 py-2 text-sm text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300">
            Card added. Write the next one.
          </p>
        )}

        <fieldset>
          <legend className="text-sm font-medium text-slate-700 dark:text-slate-200">Card type</legend>
          <div className="mt-1.5 grid grid-cols-3 gap-2">
            {kinds.map(({ kind, description }) => (
              <label
                key={kind}
                className={`flex cursor-pointer flex-col rounded-lg border px-3 py-2 text-sm transition has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-indigo-500 ${
                  draft.kind === kind
                    ? 'border-indigo-500 bg-indigo-50 text-indigo-800 dark:border-indigo-400 dark:bg-indigo-500/15 dark:text-indigo-200'
                    : 'border-slate-300 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800'
                } ${kindLocked && draft.kind !== kind ? 'cursor-not-allowed opacity-50' : ''}`}
              >
                <input
                  type="radio"
                  name="kind"
                  value={kind}
                  checked={draft.kind === kind}
                  disabled={kindLocked && draft.kind !== kind}
                  onChange={() => {
                    update({ kind })
                    setErrors({})
                  }}
                  className="sr-only"
                />
                <span className="font-medium">{kindLabels[kind]}</span>
                <span className="hidden text-xs opacity-75 sm:block">{description}</span>
              </label>
            ))}
          </div>
          {errors.kind && <p className="mt-1 text-sm text-red-600 dark:text-red-400">{errors.kind}</p>}
        </fieldset>

        {draft.kind === 'Basic' && (
          <>
            <TextAreaField label="Question" value={draft.question} onChange={(e) => update({ question: e.target.value })} error={errors.question} rows={2} autoFocus />
            <TextAreaField label="Answer" value={draft.answer} onChange={(e) => update({ answer: e.target.value })} error={errors.answer} />
          </>
        )}

        {draft.kind === 'Cloze' && (
          <div className="space-y-2">
            <TextAreaField
              ref={clozeRef}
              label="Text with gaps"
              value={draft.text}
              onChange={(e) => update({ text: e.target.value })}
              error={errors.text}
              rows={4}
              placeholder="The powerhouse of the cell is the {{c1::mitochondrion}}."
              hint="Mark each gap as {{c1::answer}}, optionally with a hint: {{c1::answer::hint}}."
              autoFocus
            />
            <button type="button" className={buttonClass('secondary', 'sm')} onClick={makeGap}>
              Make gap from selection
            </button>
          </div>
        )}

        {draft.kind === 'MultipleChoice' && (
          <>
            <TextAreaField label="Question" value={draft.question} onChange={(e) => update({ question: e.target.value })} error={errors.question} rows={2} autoFocus />
            <fieldset className="space-y-2">
              <legend className="text-sm font-medium text-slate-700 dark:text-slate-200">Options — select the correct one</legend>
              {draft.options.map((option, index) => {
                const letter = String.fromCharCode(65 + index)
                return (
                  <div key={index} className="flex items-center gap-2">
                    <input
                      type="radio"
                      name="correct"
                      checked={draft.correctIndex === index}
                      onChange={() => update({ correctIndex: index })}
                      aria-label={`Option ${letter} is correct`}
                      className="size-4 shrink-0 accent-indigo-600"
                    />
                    <input
                      type="text"
                      value={option}
                      onChange={(e) => setOption(index, e.target.value)}
                      aria-label={`Option ${letter}`}
                      placeholder={`Option ${letter}`}
                      aria-invalid={errors.options && !option.trim() ? true : undefined}
                      className="block w-full min-w-0 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-900"
                    />
                    <button
                      type="button"
                      onClick={() => removeOption(index)}
                      disabled={draft.options.length <= cardLimits.minOptions}
                      aria-label={`Remove option ${letter}`}
                      className={`${buttonClass('ghost', 'sm')} shrink-0`}
                    >
                      ✕
                    </button>
                  </div>
                )
              })}
              {errors.options && <p className="text-sm text-red-600 dark:text-red-400">{errors.options}</p>}
              {errors.correctIndex && <p className="text-sm text-red-600 dark:text-red-400">{errors.correctIndex}</p>}
              <button
                type="button"
                className={buttonClass('secondary', 'sm')}
                disabled={draft.options.length >= cardLimits.maxOptions}
                onClick={() => update({ options: [...draft.options, ''] })}
              >
                Add option
              </button>
            </fieldset>
          </>
        )}

        <TextAreaField
          label="Explanation (optional)"
          value={draft.explanation}
          onChange={(e) => update({ explanation: e.target.value })}
          error={errors.explanation}
          rows={2}
          hint="Shown after answering — why the answer is right."
        />

        <div className="flex flex-col-reverse gap-2 sm:flex-row">
          <button type="button" className={buttonClass('secondary')} onClick={onCancel} disabled={pending}>
            Cancel
          </button>
          <div className="flex flex-col gap-2 sm:ml-auto sm:flex-row">
            {submitAnotherLabel && (
              <button type="submit" data-another="true" className={buttonClass('secondary')} disabled={pending}>
                {submitAnotherLabel}
              </button>
            )}
            <button type="submit" className={buttonClass('primary')} disabled={pending}>
              {pending && <Spinner />}
              {submitLabel}
            </button>
          </div>
        </div>
      </div>

      <aside aria-label="Preview" className="space-y-3 lg:sticky lg:top-20 lg:self-start">
        <p className="text-sm font-medium text-slate-700 dark:text-slate-200">Preview</p>
        <div className={`${cardSurface} overflow-hidden`}>
          <div className="p-4">
            <p className="text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400">Front</p>
            <p className="mt-1 min-h-6 break-words whitespace-pre-wrap">{preview?.front || <span className="text-slate-400">…</span>}</p>
            {draft.kind === 'MultipleChoice' && (
              <ol className="mt-2 space-y-1 text-sm text-slate-600 dark:text-slate-400">
                {draft.options.map((o, i) => (
                  <li key={i}>
                    {String.fromCharCode(65 + i)}. {o || '…'}
                  </li>
                ))}
              </ol>
            )}
          </div>
          <div className="border-t border-dashed border-slate-200 bg-slate-50 p-4 dark:border-slate-700 dark:bg-slate-800/40">
            <p className="text-xs font-medium tracking-wide text-slate-500 uppercase dark:text-slate-400">Back</p>
            <p className="mt-1 min-h-6 break-words whitespace-pre-wrap text-slate-700 dark:text-slate-300">
              {preview?.back || <span className="text-slate-400">…</span>}
            </p>
            {draft.explanation.trim() && <p className="mt-2 text-sm text-slate-500 italic dark:text-slate-400">{draft.explanation.trim()}</p>}
          </div>
        </div>
      </aside>
    </form>
  )
}
