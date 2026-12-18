import type { CardKind } from './cards'
import { apiGet, apiRequest } from './client'

export type QuizStatus = 'Created' | 'InProgress' | 'Submitted' | 'Graded' | 'Abandoned'

export interface QuizSummary {
  id: string
  status: QuizStatus
  questionCount: number
  /** Correct answers and percentage; null until graded. */
  score: number | null
  percent: number | null
  startedAt: string | null
  expiresAt: string | null
  finishedAt: string | null
}

export interface QuizQuestionResult {
  isCorrect: boolean
  /** One text, or one per gap of a cloze question. */
  correctAnswers: string[]
  explanation: string | null
  cardId: string | null
}

export interface QuizQuestion {
  id: string
  order: number
  kind: CardKind
  /** Empty in a finished quiz when the card was deleted; all other texts are gone too. */
  prompt: string
  /** Options of a multiple-choice question, else empty. */
  options: string[]
  /** One entry per text box (a hint or null); empty for multiple choice. */
  hints: (string | null)[]
  /** Typed texts, or the zero-based number of the chosen option. Empty when unanswered. */
  givenAnswers: string[]
  /** The server sends this only after the quiz is graded. */
  result: QuizQuestionResult | null
}

export interface Quiz {
  /** Null once the deck is deleted; the questions are gone then. */
  deckId: string | null
  deckTitle: string | null
  summary: QuizSummary
  questions: QuizQuestion[]
}

export interface QuizAnswer {
  questionId: string
  values: string[]
}

/** Limits shared with the API. */
export const quizLimits = { questions: 50, answer: 2000 } as const

export const quizKeys = {
  list: (deckId: string) => ['quizzes', 'list', deckId] as const,
  detail: (id: string) => ['quizzes', 'detail', id] as const,
}

export function startQuiz(deckId: string, count: number, kinds: CardKind[]): Promise<Quiz> {
  return apiRequest<Quiz>(`/decks/${deckId}/quizzes`, { method: 'POST', body: { count, kinds } })
}

export function fetchQuizzes(deckId: string, signal?: AbortSignal): Promise<QuizSummary[]> {
  return apiGet<QuizSummary[]>(`/decks/${deckId}/quizzes`, signal)
}

export function fetchQuiz(id: string, signal?: AbortSignal): Promise<Quiz> {
  return apiGet<Quiz>(`/quizzes/${id}`, signal)
}

export function saveQuizAnswer(id: string, questionId: string, values: string[]): Promise<void> {
  return apiRequest<void>(`/quizzes/${id}/answers/${questionId}`, { method: 'PUT', body: { values } })
}

export function submitQuiz(id: string, answers: QuizAnswer[]): Promise<Quiz> {
  return apiRequest<Quiz>(`/quizzes/${id}/submit`, { method: 'POST', body: { answers } })
}

export function abandonQuiz(id: string): Promise<QuizSummary> {
  return apiRequest<QuizSummary>(`/quizzes/${id}/abandon`, { method: 'POST' })
}
