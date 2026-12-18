import { apiGet, apiRequest } from './client'

export const cardStatuses = ['Draft', 'New', 'Learning', 'Mature', 'Suspended', 'Rejected'] as const
export type CardStatus = (typeof cardStatuses)[number]

export interface Deck {
  id: string
  title: string
  subject: string | null
  tags: string[]
  isArchived: boolean
  /** Copied from a deck another student shared. */
  isCopy: boolean
  sharedGroupCount: number
  /** Cards that are not rejected. */
  cardCount: number
  cardCounts: Record<CardStatus, number>
  createdAt: string
  updatedAt: string
}

export interface SaveDeckRequest {
  title: string
  subject: string | null
  tags: string[]
}

/** Limits shared with the API (Deck entity). */
export const deckLimits = { title: 100, subject: 100, tags: 10, tag: 30 } as const

export const deckKeys = {
  all: ['decks'] as const,
  list: (archived: boolean) => ['decks', 'list', { archived }] as const,
  detail: (id: string) => ['decks', 'detail', id] as const,
}

export function fetchDecks(archived: boolean, signal?: AbortSignal): Promise<Deck[]> {
  return apiGet<Deck[]>(`/decks${archived ? '?archived=true' : ''}`, signal)
}

export function fetchDeck(id: string, signal?: AbortSignal): Promise<Deck> {
  return apiGet<Deck>(`/decks/${id}`, signal)
}

export function createDeck(request: SaveDeckRequest): Promise<Deck> {
  return apiRequest<Deck>('/decks', { method: 'POST', body: request })
}

export function updateDeck(id: string, request: SaveDeckRequest): Promise<Deck> {
  return apiRequest<Deck>(`/decks/${id}`, { method: 'PUT', body: request })
}

export function setDeckArchived(id: string, archived: boolean): Promise<Deck> {
  return apiRequest<Deck>(`/decks/${id}/${archived ? 'archive' : 'unarchive'}`, { method: 'POST' })
}

export function deleteDeck(id: string): Promise<void> {
  return apiRequest<void>(`/decks/${id}`, { method: 'DELETE' })
}
