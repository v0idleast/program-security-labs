import { apiGet, apiRequest } from './client'
import type { CardKind, GenerationProvider } from './cards'

export type RequestedGenerator = 'Auto' | 'RuleBased'
export type GenerationJobStatus = 'Queued' | 'Running' | 'Succeeded' | 'FallbackUsed' | 'Failed' | 'Cancelled'

/** A background request to generate cards from one document. */
export interface GenerationJob {
  id: string
  documentId: string | null
  status: GenerationJobStatus
  requestedCount: number
  kinds: CardKind[]
  requestedGenerator: RequestedGenerator
  provider: GenerationProvider
  model: string | null
  aiCards: number
  ruleCards: number
  discardedCards: number
  fallbackReason: string | null
  errorMessage: string | null
  jobsAhead: number
  estimatedSecondsLeft: number | null
  createdAt: string
  startedAt: string | null
  finishedAt: string | null
}

export interface AiModel {
  name: string
  label: string
  description: string | null
  isDefault: boolean
  isInstalled: boolean
  secondsPerCardFast: number
  secondsPerCardSlow: number
}

export interface AiStatus {
  provider: GenerationProvider
  isAvailable: boolean
  reason: string | null
  models: AiModel[]
  quota: { limit: number; used: number; remaining: number }
  maxCardsPerJob: number
  activeJobId: string | null
}

export interface GenerateRequest {
  count: number
  kinds: CardKind[]
  generator: RequestedGenerator
  model: string | null
}

export const generationKeys = {
  status: ['ai-status'] as const,
  jobs: (deckId: string) => ['generation-jobs', deckId] as const,
}

export function fetchAiStatus(signal?: AbortSignal): Promise<AiStatus> {
  return apiGet<AiStatus>('/ai/status', signal)
}

/** The newest job of every document of a deck. */
export function fetchJobs(deckId: string, signal?: AbortSignal): Promise<GenerationJob[]> {
  return apiGet<GenerationJob[]>(`/decks/${deckId}/generation-jobs`, signal)
}

export function startGeneration(documentId: string, request: GenerateRequest): Promise<GenerationJob> {
  return apiRequest<GenerationJob>(`/documents/${documentId}/generate`, { method: 'POST', body: request })
}

export function cancelGeneration(jobId: string): Promise<GenerationJob> {
  return apiRequest<GenerationJob>(`/generation-jobs/${jobId}/cancel`, { method: 'POST' })
}
