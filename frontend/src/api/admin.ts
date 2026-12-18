import type { UserRole } from './auth'
import type { GenerationProvider } from './cards'
import { apiGet, apiRequest } from './client'
import type { AiModel } from './generation'

export interface Page<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

/** An account as administrators see it. */
export interface AdminUser {
  id: string
  email: string
  displayName: string
  role: UserRole
  isBlocked: boolean
  isSelf: boolean
  /** Own daily limit of AI cards; null = the default. */
  dailyAiQuota: number | null
  effectiveAiQuota: number
  aiCardsToday: number
  createdAt: string
  twoFactorEnabled: boolean
}

export interface AdminAi {
  provider: GenerationProvider
  isPaid: boolean
  isAvailable: boolean
  reason: string | null
  models: (AiModel & { sizeBytes: number | null; build: string | null })[]
  defaultDailyQuota: number
  maxCardsPerJob: number
  requestTimeoutSeconds: number
  activeJobs: number
}

export interface Usage {
  totals: { users: number; blockedUsers: number; decks: number; cards: number; documents: number; reviews: number; groups: number }
  jobs: number
  failedJobs: number
  fallbackJobs: number
  aiCards: number
  ruleCards: number
  seconds: number
  inputTokens: number
  outputTokens: number
  daily: { date: string; aiCards: number; ruleCards: number }[]
  models: { model: string; jobs: number; aiCards: number }[]
}

export const auditActions = ['Register', 'SignIn', 'GenerateCards', 'DeleteDeck', 'DeleteDocument', 'DeleteGroup', 'BlockUser', 'UnblockUser', 'ChangeAiLimit', 'ChangePassword', 'EnableTwoFactor', 'DisableTwoFactor', 'RenewRecoveryCodes', 'ResetTwoFactor'] as const
export type AuditAction = (typeof auditActions)[number]
export type AuditOutcome = 'Success' | 'Denied'

export interface AuditUser {
  id: string
  displayName: string | null
  email: string | null
}

export interface AuditEntry {
  id: string
  timestamp: string
  /** null = the server itself, or somebody who was not signed in. */
  actor: AuditUser | null
  action: AuditAction
  outcome: AuditOutcome
  targetType: 'User' | 'Deck' | 'Document' | 'Group' | 'GenerationJob'
  targetId: string
  targetUser: AuditUser | null
  details: string | null
}

/** Highest daily AI limit that can be set (shared with the API). */
export const maxAiQuota = 1000

type Query = Record<string, string | number | null | undefined>

function queryString(query: Query): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value !== null && value !== undefined && value !== '') params.set(key, String(value))
  }
  return params.size > 0 ? `?${params}` : ''
}

export const adminKeys = {
  all: ['admin'] as const,
  users: (query: Query) => ['admin', 'users', query] as const,
  user: (id: string) => ['admin', 'user', id] as const,
  ai: ['admin', 'ai'] as const,
  usage: (days: number) => ['admin', 'usage', days] as const,
  audit: (query: Query) => ['admin', 'audit', query] as const,
}

export function fetchUsers(query: Query, signal?: AbortSignal): Promise<Page<AdminUser>> {
  return apiGet<Page<AdminUser>>(`/admin/users${queryString(query)}`, signal)
}

export function fetchUser(id: string, signal?: AbortSignal): Promise<AdminUser> {
  return apiGet<AdminUser>(`/admin/users/${encodeURIComponent(id)}`, signal)
}

export function setUserBlocked(id: string, blocked: boolean): Promise<AdminUser> {
  return apiRequest<AdminUser>(`/admin/users/${id}/${blocked ? 'block' : 'unblock'}`, { method: 'POST' })
}

export function resetTwoFactor(id: string): Promise<AdminUser> {
  return apiRequest<AdminUser>(`/admin/users/${id}/two-factor/reset`, { method: 'POST' })
}

export function setUserQuota(id: string, dailyAiQuota: number | null): Promise<AdminUser> {
  return apiRequest<AdminUser>(`/admin/users/${id}/quota`, { method: 'PUT', body: { dailyAiQuota } })
}

export function fetchAdminAi(signal?: AbortSignal): Promise<AdminAi> {
  return apiGet<AdminAi>('/admin/ai', signal)
}

export function fetchUsage(days: number, signal?: AbortSignal): Promise<Usage> {
  return apiGet<Usage>(`/admin/usage?days=${days}`, signal)
}

export function fetchAudit(query: Query, signal?: AbortSignal): Promise<Page<AuditEntry>> {
  return apiGet<Page<AuditEntry>>(`/admin/audit${queryString(query)}`, signal)
}
