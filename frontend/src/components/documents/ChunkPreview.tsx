import { useQuery } from '@tanstack/react-query'
import { documentKeys, fetchChunks } from '../../api/documents'
import { ErrorState } from '../StatePanels'
import { Spinner } from '../Spinner'

/** The extracted text of a document, section by section, as it will be used for card generation. */
export function ChunkPreview({ documentId }: { documentId: string }) {
  const chunks = useQuery({ queryKey: documentKeys.chunks(documentId), queryFn: ({ signal }) => fetchChunks(documentId, signal) })

  if (chunks.isPending)
    return (
      <p role="status" className="flex items-center gap-2 py-3 text-sm text-slate-500 dark:text-slate-400">
        <Spinner /> Loading text…
      </p>
    )
  if (chunks.isError) return <ErrorState message="Could not load the extracted text." onRetry={() => chunks.refetch()} />

  return (
    <ol aria-label="Extracted sections" className="max-h-96 space-y-3 overflow-y-auto rounded-lg bg-slate-50 p-3 dark:bg-slate-950/60">
      {chunks.data.map((chunk) => (
        <li key={chunk.id} className="space-y-1">
          <p className="text-xs font-semibold text-slate-500 dark:text-slate-400">
            Section {chunk.order + 1}
            {chunk.heading && <span className="font-medium text-slate-700 dark:text-slate-200"> · {chunk.heading}</span>}
            <span className="font-normal"> · ~{chunk.tokenEstimate.toLocaleString('en-US')} tokens</span>
          </p>
          <p className="text-sm break-words whitespace-pre-line text-slate-700 dark:text-slate-300">{chunk.text}</p>
        </li>
      ))}
    </ol>
  )
}
