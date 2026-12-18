import { useQueryClient } from '@tanstack/react-query'
import { useId, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { cardKeys } from '../../api/cards'
import { ApiError } from '../../api/client'
import { deckKeys, deckLimits, type Deck } from '../../api/decks'
import { reviewKeys } from '../../api/reviews'
import { importCards, importLimits, type ImportResult } from '../../api/transfer'
import { plural } from '../../lib/stats'
import { skippedText, validateImportFile } from '../../lib/transfer'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface ImportDialogProps {
  /** Deck to add the cards to; without it a new deck is created. */
  deck?: Pick<Deck, 'id' | 'title'>
  onClose: () => void
}

/** Imports cards from a file in two steps: the server checks the file, then the student confirms. */
export function ImportDialog({ deck, onClose }: ImportDialogProps) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const inputId = useId()
  const [file, setFile] = useState<File | null>(null)
  const [title, setTitle] = useState('')
  const [check, setCheck] = useState<ImportResult | null>(null)
  const [done, setDone] = useState<ImportResult | null>(null)
  const [busy, setBusy] = useState<'check' | 'import' | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [titleError, setTitleError] = useState<string | undefined>()

  async function send(step: 'check' | 'import', chosen: File) {
    setBusy(step)
    setError(null)
    setTitleError(undefined)
    try {
      const result = await importCards(chosen, { deckId: deck?.id, title: step === 'import' && !deck ? title.trim() : undefined, dryRun: step === 'check' })
      if (step === 'check') {
        setCheck(result)
        setTitle(result.deckTitle)
      } else {
        await Promise.all([deckKeys.all, cardKeys.all, reviewKeys.all].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
        setDone(result)
      }
    } catch (e) {
      const fields = e instanceof ApiError ? e.fieldErrors : {}
      if (fields.title && step === 'import') setTitleError(fields.title)
      else setError(fields.file ?? Object.values(fields)[0] ?? errorMessage(e, 'The file could not be imported. Please try again.'))
    } finally {
      setBusy(null)
    }
  }

  function choose(chosen: File | undefined) {
    if (!chosen) return
    const problem = validateImportFile(chosen)
    setFile(chosen)
    setCheck(null)
    setError(problem)
    if (!problem) void send('check', chosen)
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    if (!file || !check || check.cards === 0) return
    if (!deck && title.trim() === '') setTitleError('Give the deck a title.')
    else void send('import', file)
  }

  if (done) {
    const skipped = skippedText(done)
    return (
      <Modal title="Import finished" onClose={onClose}>
        <p role="status" className="text-sm">
          <strong>{plural(done.cards, 'card')}</strong> added to “{done.deckTitle}”{skipped && `, ${skipped} skipped`}.
          {done.drafts > 0 && ` ${plural(done.drafts, 'card')} came in as drafts for you to review.`}
        </p>
        <Problems result={done} />
        <div className="mt-5 flex justify-end">
          <button
            type="button"
            className={buttonClass('primary')}
            onClick={() => {
              onClose()
              if (!deck) navigate(`/decks/${done.deckId}`)
            }}
          >
            {deck ? 'Done' : 'Open deck'}
          </button>
        </div>
      </Modal>
    )
  }

  return (
    <Modal
      title={deck ? `Import cards into “${deck.title}”` : 'Import a deck'}
      description={`A StudyForge file (.json) or a table (.csv), up to 5 MB and ${importLimits.maxCards.toLocaleString('en')} cards. Nothing is saved until you confirm.`}
      onClose={busy ? () => {} : onClose}
    >
      <form noValidate onSubmit={submit} className="space-y-4">
        <label
          htmlFor={inputId}
          className="flex cursor-pointer flex-wrap items-center gap-3 rounded-lg border border-dashed border-slate-300 px-3 py-3 text-sm focus-within:outline-2 focus-within:outline-indigo-500 hover:border-indigo-400 dark:border-slate-700 dark:hover:border-indigo-500"
        >
          <span className={buttonClass('secondary', 'sm')}>{file ? 'Choose another file' : 'Choose a file'}</span>
          <span className="min-w-0 flex-1 truncate text-slate-600 dark:text-slate-400">{file?.name ?? 'No file chosen'}</span>
          <input
            id={inputId}
            type="file"
            accept=".json,.csv"
            aria-label="File to import"
            className="sr-only"
            disabled={busy !== null}
            onChange={(e) => {
              choose(e.target.files?.[0])
              e.target.value = '' // so that a corrected file with the same name can be chosen again
            }}
          />
        </label>

        {busy === 'check' && (
          <p role="status" className="flex items-center gap-2 text-sm text-slate-500 dark:text-slate-400">
            <Spinner /> Checking the file…
          </p>
        )}
        {error && <FormAlert message={error} />}
        {check && (
          <>
            <Summary result={check} />
            {!deck && check.cards > 0 && (
              <TextField label="Deck title" value={title} maxLength={deckLimits.title} error={titleError} onChange={(e) => setTitle(e.target.value)} />
            )}
          </>
        )}
        {!file && <FormatHelp />}

        <div className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={busy !== null}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={busy !== null || !check || check.cards === 0}>
            {busy === 'import' && <Spinner />}
            {check && check.cards > 0 ? `Import ${plural(check.cards, 'card')}` : 'Import'}
          </button>
        </div>
      </form>
    </Modal>
  )
}

function Summary({ result }: { result: ImportResult }) {
  const skipped = skippedText(result)
  return (
    <div className="space-y-3">
      <p role="status" className="text-sm">
        {result.cards > 0 ? (
          <>
            <strong>{plural(result.cards, 'card')}</strong> can be imported{skipped && `; ${skipped} will be skipped`}.
          </>
        ) : (
          <>There is nothing new to import{skipped && `: ${skipped}`}.</>
        )}
      </p>
      {result.preview.length > 0 && (
        <ul aria-label="First cards" className="space-y-1.5">
          {result.preview.map((card, i) => (
            <li key={i} className="rounded-lg bg-slate-100 px-3 py-2 text-sm dark:bg-slate-800/70">
              <span className="line-clamp-2 font-medium break-words">{card.front}</span>
              <span className="line-clamp-1 break-words text-slate-600 dark:text-slate-400">{card.back}</span>
            </li>
          ))}
        </ul>
      )}
      <Problems result={result} />
    </div>
  )
}

function Problems({ result }: { result: ImportResult }) {
  if (result.problems.length === 0) return null
  const hidden = result.invalid - result.problems.length
  return (
    <details className="mt-3 text-sm" open={result.problems.length <= 5}>
      <summary className="cursor-pointer font-medium text-amber-800 dark:text-amber-300">What is wrong with {plural(result.invalid, 'card')}</summary>
      <ul className="mt-2 max-h-40 space-y-1 overflow-y-auto text-slate-700 dark:text-slate-300">
        {result.problems.map((p) => (
          <li key={p.position}>
            <span className="font-medium">{p.position}:</span> {p.message}
          </li>
        ))}
        {hidden > 0 && <li>… and {hidden.toLocaleString('en')} more</li>}
      </ul>
    </details>
  )
}

function FormatHelp() {
  return (
    <details className="text-sm text-slate-600 dark:text-slate-400">
      <summary className="cursor-pointer font-medium">How to write a CSV file</summary>
      <div className="mt-2 space-y-2">
        <p>
          The first row names the columns. <code>question</code> and <code>answer</code> are enough; optional are <code>kind</code> (Basic, Cloze or MultipleChoice),{' '}
          <code>option1</code> … <code>option6</code>, <code>correct</code> (number of the right option) and <code>explanation</code>.
        </p>
        <pre className="overflow-x-auto rounded-lg bg-slate-100 p-2 text-xs dark:bg-slate-800/70">{`kind,question,answer,option1,option2,correct
Basic,What is osmosis?,Diffusion of water,,,
Cloze,Water is {{c1::H2O}}.,,,,
MultipleChoice,Capital of Ukraine?,,Lviv,Kyiv,2`}</pre>
      </div>
    </details>
  )
}
