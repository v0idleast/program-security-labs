import { vi } from 'vitest'

export interface MockReply {
  status?: number
  body?: unknown
}

type Handler = MockReply | ((init: RequestInit | undefined) => MockReply)

const anonymous: MockReply = { status: 401, body: { title: 'Authentication failed' } }

/**
 * Replaces global fetch with a small fake API keyed by "METHOD /path". Unless overridden, health
 * is healthy and there is no session (refresh → 401). Unknown routes answer 404.
 */
export function mockApi(handlers: Record<string, Handler> = {}) {
  const routes: Record<string, Handler> = {
    'GET /api/health': { body: { status: 'Healthy', version: '1.0.0', checks: {} } },
    'POST /api/auth/refresh': anonymous,
    'GET /api/auth/two-factor': { body: { isEnabled: false, enabledAt: null, recoveryCodesLeft: 0, isRequired: false } },
    'POST /api/auth/logout': { status: 204 },
    ...handlers,
  }
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const key = `${init?.method ?? 'GET'} ${String(input)}`
    const handler = routes[key]
    const reply = typeof handler === 'function' ? handler(init) : (handler ?? { status: 404, body: { title: 'Not Found' } })
    const status = reply.status ?? 200
    return new Response(status === 204 ? null : JSON.stringify(reply.body ?? {}), {
      status,
      headers: { 'Content-Type': 'application/json' },
    })
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

export const sampleUser = {
  id: '6f1c2a8e-0000-4000-8000-000000000001',
  email: 'ann@uni.test',
  displayName: 'Ann Smith',
  role: 'Student',
  createdAt: '2026-11-30T10:00:00Z',
  twoFactorEnabled: false,
  mustSetUpTwoFactor: false,
} as const

export function session(accessToken = 'token-1', user: object = sampleUser) {
  return { body: { user, accessToken, accessTokenExpiresAt: '2026-12-01T12:15:00Z' } }
}
