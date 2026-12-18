import { browserTimeZone } from '../lib/timeZone'
import { apiGet, apiRequest } from './client'
import type { CardContent, CardKind } from './cards'
import type { CardStatus } from './decks'

export type SchedulerKind = 'Sm2' | 'Leitner'

/** Interval (days) the matching grade button would give. */
export interface GradePreview {
  grade: number
  intervalDays: number
}

export interface DueCard {
  cardId: string
  deckId: string
  deckTitle: string
  kind: CardKind
  status: CardStatus
  front: string
  back: string
  explanation: string | null
  content: CardContent
  isNew: boolean
  intervalDays: number
  easeFactor: number
  repetitions: number
  dueAt: string | null
  grades: GradePreview[]
}

export interface ReviewQueue {
  scheduler: SchedulerKind
  dueCount: number
  newCount: number
  newCardsPerDay: number
  newCardsLeftToday: number
  cards: DueCard[]
}

export interface ReviewResult {
  cardId: string
  grade: number
  status: CardStatus
  previousIntervalDays: number
  intervalDays: number
  easeFactor: number
  repetitions: number
  dueAt: string
}

export const reviewKeys = {
  all: ['reviews'] as const,
  /** Due counts shown on deck pages; refreshed whenever a page shows them. */
  queue: (deckId: string | null) => ['reviews', 'queue', { deckId }] as const,
  /** Snapshot used by a running review session (never refetched in the background). */
  session: (deckId: string | null) => ['reviews', 'session', { deckId }] as const,
}

/** Cards are due by the calendar day of the browser's time zone. */
export function reviewQueuePath(deckId: string | null): string {
  const params = new URLSearchParams()
  if (deckId) params.set('deckId', deckId)
  const zone = browserTimeZone()
  if (zone) params.set('timeZone', zone)
  return `/reviews/due?${params}`
}

export function fetchReviewQueue(deckId: string | null, signal?: AbortSignal): Promise<ReviewQueue> {
  return apiGet<ReviewQueue>(reviewQueuePath(deckId), signal)
}

export function submitReview(cardId: string, grade: number, elapsedMs: number): Promise<ReviewResult> {
  return apiRequest<ReviewResult>('/reviews', { method: 'POST', body: { cardId, grade, elapsedMs, timeZone: browserTimeZone() } })
}
