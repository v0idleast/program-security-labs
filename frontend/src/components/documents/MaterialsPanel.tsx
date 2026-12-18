import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { cardKeys } from '../../api/cards'
import { deckKeys, type Deck } from '../../api/decks'
import { deleteDocument, documentKeys, fetchDocuments, retryDocument, type StudyDocument } from '../../api/documents'
import { cancelGeneration, fetchJobs, generationKeys } from '../../api/generation'
import { isPending } from '../../lib/documents'
import { dismissedJobs, dismissJob, isActive } from '../../lib/generation'
import { errorMessage } from '../../lib/ui'
import { ConfirmDialog } from '../ConfirmDialog'
import { FormAlert } from '../forms/FormAlert'
import { GenerateDialog } from '../generation/GenerateDialog'
import { JobPanel } from '../generation/JobPanel'
import { EmptyState, ErrorState, LoadingState } from '../StatePanels'
import { DocumentListItem } from './DocumentListItem'
import { PasteTextForm } from './PasteTextForm'
import { UploadZone } from './UploadZone'

/** How often the list is refreshed while a document is still being processed. */
export const POLL_INTERVAL_MS = 1500

/** "Materials" tab of a deck: add lecture files or text, follow their processing, read the extracted text. */
export function MaterialsPanel({ deck }: { deck: Deck }) {
  const queryClient = useQueryClient()
  const [mode, setMode] = useState<'upload' | 'paste'>('upload')
  const [toDelete, setToDelete] = useState<StudyDocument | null>(null)
  const [toGenerate, setToGenerate] = useState<StudyDocument | null>(null)
  const [dismissed, setDismissed] = useState(dismissedJobs)
  const [actionError, setActionError] = useState<string | null>(null)

  const documents = useQuery({
    queryKey: documentKeys.list(deck.id),
    queryFn: ({ signal }) => fetchDocuments(deck.id, signal),
    // Poll only while the background worker still has something to do.
    refetchInterval: (query) => (query.state.data?.some((d) => isPending(d.status)) ? POLL_INTERVAL_MS : false),
  })

  const jobs = useQuery({
    queryKey: generationKeys.jobs(deck.id),
    queryFn: ({ signal }) => fetchJobs(deck.id, signal),
    refetchInterval: (query) => (query.state.data?.some(isActive) ? POLL_INTERVAL_MS : false),
  })

  // New drafts or a finished job change the card counts shown elsewhere on the page.
  const progress = jobs.data?.map((j) => `${j.id}:${j.status}:${j.aiCards + j.ruleCards}`).join(' ')
  useEffect(() => {
    if (!progress) return
    void queryClient.invalidateQueries({ queryKey: deckKeys.all })
    void queryClient.invalidateQueries({ queryKey: cardKeys.all })
    void queryClient.invalidateQueries({ queryKey: documentKeys.list(deck.id) })
  }, [progress, queryClient, deck.id])

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: documentKeys.list(deck.id) }),
      queryClient.invalidateQueries({ queryKey: generationKeys.jobs(deck.id) }),
    ])
  const retry = useMutation({
    mutationFn: retryDocument,
    onMutate: () => setActionError(null),
    onSuccess: refresh,
    onError: (error) => setActionError(errorMessage(error, 'The document could not be queued again. Please try again.')),
  })

  const cancel = useMutation({
    mutationFn: cancelGeneration,
    onMutate: () => setActionError(null),
    onSettled: refresh,
    onError: (error) => setActionError(errorMessage(error, 'The generation could not be cancelled. Please try again.')),
  })

  return (
    <section aria-label="Materials" className="space-y-5">
      {deck.isArchived ? (
        <p className="rounded-lg border border-slate-200 bg-slate-100 px-3 py-2.5 text-sm text-slate-700 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
          Materials of an archived deck are read-only. Restore the deck to add or remove materials.
        </p>
      ) : (
        <div className="space-y-3">
          <div role="group" aria-label="Add material" className="inline-flex rounded-lg border border-slate-300 p-0.5 dark:border-slate-700">
            {(['upload', 'paste'] as const).map((value) => (
              <button
                key={value}
                type="button"
                aria-pressed={mode === value}
                onClick={() => setMode(value)}
                className={`rounded-md px-3 py-1.5 text-sm font-medium transition ${
                  mode === value
                    ? 'bg-indigo-600 text-white dark:bg-indigo-500'
                    : 'text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800'
                }`}
              >
                {value === 'upload' ? 'Upload file' : 'Paste text'}
              </button>
            ))}
          </div>
          {mode === 'upload' ? <UploadZone deckId={deck.id} /> : <PasteTextForm deckId={deck.id} onDone={() => setMode('upload')} />}
        </div>
      )}

      {actionError && <FormAlert message={actionError} />}

      {documents.isPending && <LoadingState label="Loading materials…" />}
      {documents.isError && <ErrorState message="Could not load the materials." onRetry={() => documents.refetch()} />}
      {documents.data?.length === 0 && (
        <EmptyState
          title="No materials yet"
          text="Upload lecture slides or notes, or paste text. StudyForge extracts the text and splits it into sections for generating flashcards."
        />
      )}
      {documents.data && documents.data.length > 0 && (
        <ul className="space-y-3" aria-label="Materials list">
          {documents.data.map((document) => {
            const job = jobs.data?.find((j) => j.documentId === document.id && !dismissed.includes(j.id))
            return (
              <li key={document.id}>
                <DocumentListItem
                  document={document}
                  readOnly={deck.isArchived}
                  busy={retry.isPending}
                  onRetry={() => retry.mutate(document.id)}
                  onDelete={() => setToDelete(document)}
                  onGenerate={() => setToGenerate(document)}
                >
                  {job && (
                    <JobPanel
                      job={job}
                      deckId={deck.id}
                      readOnly={deck.isArchived}
                      cancelling={cancel.isPending}
                      onCancel={() => cancel.mutate(job.id)}
                      onTryAgain={() => setToGenerate(document)}
                      onDismiss={() => setDismissed(dismissJob(job.id))}
                    />
                  )}
                </DocumentListItem>
              </li>
            )
          })}
        </ul>
      )}

      {toGenerate && <GenerateDialog document={toGenerate} onClose={() => setToGenerate(null)} onStarted={refresh} />}
      {toDelete && (
        <ConfirmDialog
          title={`Delete “${toDelete.fileName}”?`}
          description="The file and its extracted text will be deleted permanently. Cards already created from it stay in the deck."
          confirmLabel="Delete material"
          onClose={() => setToDelete(null)}
          onConfirm={async () => {
            await deleteDocument(toDelete.id)
            queryClient.removeQueries({ queryKey: documentKeys.chunks(toDelete.id) })
            await refresh()
          }}
        />
      )}
    </section>
  )
}
