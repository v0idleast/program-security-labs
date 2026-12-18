import { documentLimits, type DocumentStatus, type StudyDocument } from '../api/documents'

/** Value for the file input's `accept` attribute. */
export const acceptedFiles = documentLimits.extensions.map((e) => `.${e}`).join(',')

/**
 * Quick checks before uploading, so obvious mistakes do not need a round trip.
 * The server validates again (including the file content).
 */
export function validateFile(file: Pick<File, 'name' | 'size'>): string | null {
  const extension = file.name.includes('.') ? file.name.split('.').pop()!.toLowerCase() : ''
  if (extension === 'doc') return 'Old Word documents (.doc) are not supported. Save the file as .docx and upload it again.'
  if (!(documentLimits.extensions as readonly string[]).includes(extension)) return 'Unsupported file type. Upload a PDF, DOCX or TXT file.'
  if (file.size === 0) return 'The file is empty.'
  if (file.size > documentLimits.maxBytes) return 'The file is larger than 10 MB.'
  return null
}

/** Pasted text length check, mirroring the API rule. */
export function validatePastedText(text: string): string | null {
  const length = text.trim().length
  if (length < documentLimits.pasteMin) return `Paste at least ${documentLimits.pasteMin} characters of text.`
  if (length > documentLimits.pasteMax) return `Paste at most ${documentLimits.pasteMax.toLocaleString('en-US')} characters of text.`
  return null
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`
  if (bytes < 1024 ** 3) return `${(bytes / 1024 ** 2).toFixed(1)} MB`
  return `${(bytes / 1024 ** 3).toFixed(1)} GB`
}

/** Statuses in which the background worker still has to do something; the UI polls while any document is in one. */
export function isPending(status: DocumentStatus): boolean {
  return status === 'Uploaded' || status === 'Extracting' || status === 'Generating'
}

export type StatusTone = 'neutral' | 'progress' | 'success' | 'error'

/** Student-facing wording for each processing state. */
export const statusInfo: Record<DocumentStatus, { label: string; tone: StatusTone }> = {
  Uploaded: { label: 'Queued', tone: 'progress' },
  Extracting: { label: 'Extracting text', tone: 'progress' },
  Chunked: { label: 'Text ready', tone: 'success' },
  Generating: { label: 'Generating cards', tone: 'progress' },
  Ready: { label: 'Cards generated', tone: 'success' },
  Failed: { label: 'Failed', tone: 'error' },
}

/** One-line summary under the file name, e.g. "PDF · 2 pages · 1.2 MB · 5 sections". */
export function documentSummary(document: StudyDocument): string {
  const parts: string[] = [document.isPasted ? 'Pasted text' : { Pdf: 'PDF', Docx: 'Word', PlainText: 'Text' }[document.fileType]]
  if (document.pageCount) parts.push(`${document.pageCount} ${document.pageCount === 1 ? 'page' : 'pages'}`)
  parts.push(formatBytes(document.sizeBytes))
  if (document.chunkCount > 0) parts.push(`${document.chunkCount} ${document.chunkCount === 1 ? 'section' : 'sections'}`)
  return parts.join(' · ')
}
