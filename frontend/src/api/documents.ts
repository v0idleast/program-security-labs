import { apiGet, apiRequest } from './client'

export const documentStatuses = ['Uploaded', 'Extracting', 'Chunked', 'Generating', 'Ready', 'Failed'] as const
export type DocumentStatus = (typeof documentStatuses)[number]
export type DocumentFileType = 'Pdf' | 'Docx' | 'PlainText'

/** Study material of a deck: an uploaded file or pasted text, processed in the background. */
export interface StudyDocument {
  id: string
  deckId: string
  fileName: string
  fileType: DocumentFileType
  isPasted: boolean
  sizeBytes: number
  status: DocumentStatus
  errorMessage: string | null
  pageCount: number | null
  characterCount: number
  chunkCount: number
  createdAt: string
  updatedAt: string
  processedAt: string | null
}

/** A section of extracted text. */
export interface Chunk {
  id: string
  order: number
  heading: string | null
  text: string
  tokenEstimate: number
}

export interface PasteTextRequest {
  title: string | null
  text: string
}

/** Limits shared with the API. */
export const documentLimits = {
  maxBytes: 10 * 1024 * 1024,
  pasteMin: 20,
  pasteMax: 200_000,
  extensions: ['pdf', 'docx', 'txt', 'md', 'markdown', 'text'],
} as const

export const documentKeys = {
  all: ['documents'] as const,
  list: (deckId: string) => ['documents', 'list', deckId] as const,
  chunks: (documentId: string) => ['documents', 'chunks', documentId] as const,
}

export function fetchDocuments(deckId: string, signal?: AbortSignal): Promise<StudyDocument[]> {
  return apiGet<StudyDocument[]>(`/decks/${deckId}/documents`, signal)
}

export function fetchChunks(documentId: string, signal?: AbortSignal): Promise<Chunk[]> {
  return apiGet<Chunk[]>(`/documents/${documentId}/chunks`, signal)
}

export function uploadDocument(deckId: string, file: File): Promise<StudyDocument> {
  const form = new FormData()
  form.append('file', file, file.name)
  return apiRequest<StudyDocument>(`/decks/${deckId}/documents`, { method: 'POST', body: form })
}

export function pasteText(deckId: string, request: PasteTextRequest): Promise<StudyDocument> {
  return apiRequest<StudyDocument>(`/decks/${deckId}/documents/text`, { method: 'POST', body: request })
}

export function retryDocument(id: string): Promise<StudyDocument> {
  return apiRequest<StudyDocument>(`/documents/${id}/retry`, { method: 'POST' })
}

export function deleteDocument(id: string): Promise<void> {
  return apiRequest<void>(`/documents/${id}`, { method: 'DELETE' })
}
