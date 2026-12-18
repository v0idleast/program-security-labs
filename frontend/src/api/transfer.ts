import type { CardKind } from './cards'
import { apiDownload, apiRequest } from './client'

export type DeckFileFormat = 'json' | 'csv'

/** Limits shared with the API. */
export const importLimits = { maxBytes: 5 * 1024 * 1024, maxCards: 2000 } as const

/** What an import did, or (dry run) would do. */
export interface ImportResult {
  dryRun: boolean
  deckId: string | null
  deckTitle: string
  cards: number
  drafts: number
  duplicates: number
  invalid: number
  /** The first wrong records. */
  problems: { position: string; message: string }[]
  /** The first cards. */
  preview: { kind: CardKind; front: string; back: string }[]
}

export interface ImportOptions {
  /** Deck to add the cards to; a new one is created if left out. */
  deckId?: string
  title?: string
  dryRun: boolean
}

export function importCards(file: File, { deckId, title, dryRun }: ImportOptions): Promise<ImportResult> {
  const form = new FormData()
  form.append('file', file)
  form.append('dryRun', String(dryRun))
  if (deckId) form.append('deckId', deckId)
  if (title) form.append('title', title)
  return apiRequest<ImportResult>('/decks/import', { method: 'POST', body: form })
}

export function exportDeck(deckId: string, format: DeckFileFormat) {
  return apiDownload(`/decks/${deckId}/export?format=${format}`)
}
