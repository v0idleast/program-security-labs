import { browserTimeZone } from '../lib/timeZone'
import { apiGet } from './client'

export interface CardProgress {
  new: number
  learning: number
  mature: number
  /** New + learning + mature. */
  total: number
  suspended: number
  masteryPercent: number | null
}

export interface DayActivity {
  /** Calendar day, `YYYY-MM-DD`. */
  date: string
  reviews: number
  remembered: number
}

export interface QuizAttempt {
  id: string
  /** Null once the deck is deleted; the result stays. */
  deckId: string | null
  deckTitle: string | null
  score: number
  questionCount: number
  finishedAt: string
  percent: number
}

export interface DeckStats {
  id: string
  title: string
  isArchived: boolean
  cards: CardProgress
  reviews: number
  accuracyPercent: number | null
  quizzes: number
  quizAccuracyPercent: number | null
}

/** Percentages are null when there is nothing to measure. */
export interface StatsOverview {
  from: string
  to: string
  hasHistory: boolean
  due: { today: number; reviews: number; newCards: number; thisWeek: number }
  streak: { current: number; longest: number; studiedToday: boolean }
  cards: CardProgress
  reviews: { total: number; remembered: number; accuracyPercent: number | null; studyDays: number; elapsedMs: number; byGrade: Record<string, number> }
  days: DayActivity[]
  quizzes: { completed: number; questions: number; correct: number; accuracyPercent: number | null; bestPercent: number | null }
  quizAttempts: QuizAttempt[]
  decks: DeckStats[]
}

export interface Heatmap {
  from: string
  to: string
  /** Days with reviews only. */
  days: DayActivity[]
}

export interface WeakTopic {
  kind: 'Section' | 'Tag'
  name: string
  deckId: string | null
  deckTitle: string | null
  reviews: number
  accuracyPercent: number | null
  averageGrade: number
}

export const statsKeys = {
  overview: (days: number, deckId: string | null) => ['stats', 'overview', { days, deckId }] as const,
  heatmap: (deckId: string | null) => ['stats', 'heatmap', { deckId }] as const,
  weakTopics: (days: number, deckId: string | null) => ['stats', 'weak-topics', { days, deckId }] as const,
}

/** Path with filters; calendar days follow the browser's time zone. */
export function statsPath(endpoint: 'overview' | 'heatmap' | 'weak-topics', deckId: string | null, days?: number): string {
  const params = new URLSearchParams()
  if (days) params.set('days', String(days))
  if (deckId) params.set('deckId', deckId)
  const zone = browserTimeZone()
  if (zone) params.set('timeZone', zone)
  return `/stats/${endpoint}?${params}`
}

export function fetchOverview(days: number, deckId: string | null, signal?: AbortSignal): Promise<StatsOverview> {
  return apiGet<StatsOverview>(statsPath('overview', deckId, days), signal)
}

export function fetchHeatmap(deckId: string | null, signal?: AbortSignal): Promise<Heatmap> {
  return apiGet<Heatmap>(statsPath('heatmap', deckId), signal)
}

export function fetchWeakTopics(days: number, deckId: string | null, signal?: AbortSignal): Promise<WeakTopic[]> {
  return apiGet<WeakTopic[]>(statsPath('weak-topics', deckId, days), signal)
}
