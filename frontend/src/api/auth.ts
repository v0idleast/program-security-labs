import { ApiError, apiRequest } from './client'

export type UserRole = 'Student' | 'Admin'

export interface User {
  id: string
  email: string
  displayName: string
  role: UserRole
  createdAt: string
}

export interface AuthResponse {
  user: User
  accessToken: string
  accessTokenExpiresAt: string
}

export interface LoginRequest {
  email: string
  password: string
}

export interface RegisterRequest {
  email: string
  password: string
  displayName: string
}

export function login(request: LoginRequest): Promise<AuthResponse> {
  return apiRequest<AuthResponse>('/auth/login', { method: 'POST', body: request, auth: false })
}

export function register(request: RegisterRequest): Promise<AuthResponse> {
  return apiRequest<AuthResponse>('/auth/register', { method: 'POST', body: request, auth: false })
}

export function logout(): Promise<void> {
  return apiRequest<void>('/auth/logout', { method: 'POST', auth: false })
}

export function fetchMe(signal?: AbortSignal): Promise<User> {
  return apiRequest<User>('/auth/me', { signal })
}

let refreshInFlight: Promise<AuthResponse | null> | null = null

/**
 * Exchanges the refresh-token cookie for a new access token; `null` when there is no valid session.
 * Concurrent callers share one request, because the server rotates the cookie on every refresh.
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshInFlight ??= refreshWithRetry().finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

async function refreshWithRetry(): Promise<AuthResponse | null> {
  for (let attempt = 0; ; attempt++) {
    try {
      return await apiRequest<AuthResponse>('/auth/refresh', { method: 'POST', auth: false })
    } catch (error) {
      if (!(error instanceof ApiError) || (error.status !== 401 && error.status !== 403)) throw error
      // Another tab may have rotated the cookie a moment ago; one retry picks up the new cookie.
      if (error.status === 403 || attempt > 0) return null
      await new Promise((resolve) => setTimeout(resolve, 250))
    }
  }
}
