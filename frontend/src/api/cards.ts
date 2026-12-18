import { apiGet, apiRequest } from './client'
import type { CardStatus } from './decks'

export type CardKind = 'Basic' | 'Cloze' | 'MultipleChoice'
export type CardOrigin = 'Manual' | 'Ai' | 'Rule'
export type GenerationProvider = 'Ollama' | 'Claude' | 'RuleBased'

export interface BasicContent {
  kind: 'Basic'
  question: string
  answer: string
}

export interface ClozeContent {
  kind: 'Cloze'
  text: string
}

export interface MultipleChoiceContent {
  kind: 'MultipleChoice'
  question: string
  options: string[]
  correctIndex: number
}

export type CardContent = BasicContent | ClozeContent | MultipleChoiceContent

export interface Card {
  id: string
  deckId: string
  kind: CardKind
  status: CardStatus
  origin: CardOrigin
  /** What generated the card, and with which AI model; null for hand-written cards. */
  provider: GenerationProvider | null
  model: string | null
  /** Read from a file, so origin, provider and model are only what the file says. */
  isImported: boolean
  /** Source section, while its document exists. */
  chunkId: string | null
  front: string
  back: string
  explanation: string | null
  content: CardContent
  createdAt: string
  updatedAt: string
}

/** The lecture text a generated card was made from. */
export interface CardSource {
  documentId: string
  documentName: string
  chunkId: string
  order: number
  heading: string | null
  text: string
}

export type CardAction = 'accept' | 'reject' | 'suspend' | 'unsuspend'

/** Limits shared with the API (card entities). */
export const cardLimits = { question: 1000, answer: 2000, clozeText: 2000, option: 300, minOptions: 2, maxOptions: 6, explanation: 1000 } as const

export const cardKeys = {
  all: ['cards'] as const,
  list: (deckId: string, status: CardStatus | null) => ['cards', 'list', deckId, { status }] as const,
  detail: (id: string) => ['cards', 'detail', id] as const,
  /** Kept outside `all`: the source of a card never changes when cards are edited. */
  source: (id: string) => ['card-source', id] as const,
}

export function fetchCards(deckId: string, status: CardStatus | null, signal?: AbortSignal): Promise<Card[]> {
  return apiGet<Card[]>(`/decks/${deckId}/cards${status ? `?status=${status}` : ''}`, signal)
}

export function fetchCard(id: string, signal?: AbortSignal): Promise<Card> {
  return apiGet<Card>(`/cards/${id}`, signal)
}

export function fetchCardSource(id: string, signal?: AbortSignal): Promise<CardSource> {
  return apiGet<CardSource>(`/cards/${id}/source`, signal)
}

export function createCard(deckId: string, content: CardContent, explanation: string | null): Promise<Card> {
  return apiRequest<Card>('/cards', { method: 'POST', body: { deckId, content, explanation } })
}

export function updateCard(id: string, content: CardContent, explanation: string | null): Promise<Card> {
  return apiRequest<Card>(`/cards/${id}`, { method: 'PUT', body: { content, explanation } })
}

export function deleteCard(id: string): Promise<void> {
  return apiRequest<void>(`/cards/${id}`, { method: 'DELETE' })
}

export function changeCardStatus(id: string, action: CardAction): Promise<Card> {
  return apiRequest<Card>(`/cards/${id}/${action}`, { method: 'POST' })
}

export function acceptDrafts(deckId: string, cardIds: string[]): Promise<{ accepted: number }> {
  return apiRequest<{ accepted: number }>('/cards/bulk-accept', { method: 'POST', body: { deckId, cardIds } })
}
