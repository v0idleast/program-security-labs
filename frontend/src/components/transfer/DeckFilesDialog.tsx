import { useState } from 'react'
import type { Deck } from '../../api/decks'
import { exportDeck, type DeckFileFormat } from '../../api/transfer'
import { saveFile } from '../../lib/transfer'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

const formats: { id: DeckFileFormat; label: string; text: string }[] = [
  { id: 'json', label: 'StudyForge file (JSON)', text: 'Title, subject, tags and cards. Best for a backup or for passing the deck on.' },
  { id: 'csv', label: 'Table (CSV)', text: 'Cards only, for Excel and other programs.' },
]

/** Export of a deck, and the way to importing into it. */
export function DeckFilesDialog({ deck, onImport, onClose }: { deck: Deck; onImport: () => void; onClose: () => void }) {
  const [busy, setBusy] = useState<DeckFileFormat | null>(null)
  const [error, setError] = useState<string | null>(null)

  async function download(format: DeckFileFormat) {
    setBusy(format)
    setError(null)
    try {
      const { blob, fileName } = await exportDeck(deck.id, format)
      saveFile(blob, fileName ?? `${deck.title}.${format}`)
    } catch (e) {
      setError(errorMessage(e, 'The deck could not be exported. Please try again.'))
    } finally {
      setBusy(null)
    }
  }

  return (
    <Modal title="Import / export" onClose={onClose}>
      <div className="space-y-5">
        {error && <FormAlert message={error} />}
        <section aria-labelledby="export-title" className="space-y-3">
          <h3 id="export-title" className="text-sm font-semibold">
            Export this deck
          </h3>
          {formats.map((format) => (
            <div key={format.id} className="flex items-center justify-between gap-3 rounded-lg border border-slate-200 px-3 py-2.5 dark:border-slate-800">
              <div className="min-w-0 text-sm">
                <p className="font-medium">{format.label}</p>
                <p className="text-slate-600 dark:text-slate-400">{format.text}</p>
              </div>
              <button type="button" aria-label={`Download as ${format.label}`} className={buttonClass('secondary', 'sm')} disabled={busy !== null} onClick={() => download(format.id)}>
                {busy === format.id && <Spinner />}
                Download
              </button>
            </div>
          ))}
          <p className="text-xs text-slate-600 dark:text-slate-400">
            Kept: all three kinds of cards, explanations, drafts, suspended cards and where a card came from. Not kept: your learning progress, review history, quizzes, materials and rejected
            cards. Imported cards start as new.
          </p>
        </section>
        {!deck.isArchived && (
          <section aria-labelledby="import-title" className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 pt-4 dark:border-slate-800">
            <div className="text-sm">
              <h3 id="import-title" className="font-semibold">
                Import cards into this deck
              </h3>
              <p className="text-slate-600 dark:text-slate-400">Cards it already has are skipped.</p>
            </div>
            <button type="button" className={buttonClass('secondary', 'sm')} onClick={onImport}>
              Import cards
            </button>
          </section>
        )}
      </div>
      <div className="mt-5 flex justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onClose}>
          Close
        </button>
      </div>
    </Modal>
  )
}
