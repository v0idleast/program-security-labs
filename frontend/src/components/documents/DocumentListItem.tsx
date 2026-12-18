import { useState, type ReactNode } from 'react'
import type { StudyDocument } from '../../api/documents'
import { documentSummary } from '../../lib/documents'
import { buttonClass, cardSurface } from '../../lib/ui'
import { ChunkPreview } from './ChunkPreview'
import { DocumentStatusBadge } from './DocumentStatusBadge'

interface DocumentListItemProps {
  document: StudyDocument
  readOnly: boolean
  busy: boolean
  onRetry: () => void
  onDelete: () => void
  onGenerate: () => void
  /** Progress or result of card generation, shown inside the item. */
  children?: ReactNode
}

const typeIcon: Record<StudyDocument['fileType'], string> = { Pdf: 'PDF', Docx: 'DOC', PlainText: 'TXT' }

export function DocumentListItem({ document, readOnly, busy, onRetry, onDelete, onGenerate, children }: DocumentListItemProps) {
  const [open, setOpen] = useState(false)
  const hasText = document.chunkCount > 0 && (document.status === 'Chunked' || document.status === 'Generating' || document.status === 'Ready')
  const previewId = `chunks-${document.id}`

  return (
    <article aria-label={document.fileName} className={`${cardSurface} space-y-3 p-4`}>
      <div className="flex items-start gap-3">
        <span
          aria-hidden="true"
          className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-indigo-50 text-[10px] font-bold tracking-wide text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300"
        >
          {document.isPasted ? 'TEXT' : typeIcon[document.fileType]}
        </span>
        <div className="min-w-0 flex-1 space-y-1">
          <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
            <h3 className="min-w-0 font-medium break-words">{document.fileName}</h3>
            <DocumentStatusBadge status={document.status} />
          </div>
          <p className="text-xs text-slate-500 dark:text-slate-400">{documentSummary(document)}</p>
          {(document.status === 'Uploaded' || document.status === 'Extracting') && (
            <p className="text-xs text-slate-500 dark:text-slate-400">This usually takes a few seconds. You can leave the page meanwhile.</p>
          )}
        </div>
      </div>

      {document.status === 'Failed' && (
        <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700 dark:bg-red-500/10 dark:text-red-300">
          {document.errorMessage ?? 'Processing failed.'}
        </p>
      )}

      {children}

      <div className="flex flex-wrap gap-2">
        {!readOnly && (document.status === 'Chunked' || document.status === 'Ready') && (
          <button type="button" className={buttonClass('primary', 'sm')} disabled={busy} onClick={onGenerate}>
            {document.status === 'Ready' ? 'Generate more cards' : 'Generate cards'}
          </button>
        )}
        {hasText && (
          <button type="button" className={buttonClass('secondary', 'sm')} aria-expanded={open} aria-controls={previewId} onClick={() => setOpen(!open)}>
            {open ? 'Hide text' : 'Show text'}
          </button>
        )}
        {!readOnly && document.status === 'Failed' && (
          <button type="button" className={buttonClass('secondary', 'sm')} disabled={busy} onClick={onRetry}>
            Retry
          </button>
        )}
        {!readOnly && (
          <button
            type="button"
            className={buttonClass('dangerGhost', 'sm')}
            aria-label={`Delete ${document.fileName}`}
            disabled={busy || document.status === 'Extracting' || document.status === 'Generating'}
            onClick={onDelete}
          >
            Delete
          </button>
        )}
      </div>

      {open && hasText && (
        <div id={previewId}>
          <ChunkPreview documentId={document.id} />
        </div>
      )}
    </article>
  )
}
