import { ApiError, apiRequest } from './client'

export type UserRole = 'Student' | 'Admin'

export interface User {
  id: string
  email: string
  displayName: string
  role: UserRole
  createdAt: string
  /** Sign-in needs a code besides the password. */
  twoFactorEnabled: boolean
  /** Rights of the role stay closed until two-factor sign-in is turned on. */
  mustSetUpTwoFactor: boolean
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

/** Answer to a right password when a code is needed too. */
export interface TwoFactorChallenge {
  challengeToken: string
  expiresAt: string
}

export interface TwoFactorStatus {
  isEnabled: boolean
  enabledAt: string | null
  recoveryCodesLeft: number
  isRequired: boolean
}

export interface TwoFactorSetup {
  secret: string
  uri: string
}

export function login(request: LoginRequest): Promise<AuthResponse | TwoFactorChallenge> {
  return apiRequest<AuthResponse | TwoFactorChallenge>('/auth/login', { method: 'POST', body: request, auth: false })
}

export function loginWithCode(challengeToken: string, code: string): Promise<AuthResponse> {
  return apiRequest<AuthResponse>('/auth/login/two-factor', { method: 'POST', body: { challengeToken, code }, auth: false })
}

export function changePassword(currentPassword: string, newPassword: string): Promise<AuthResponse> {
  return apiRequest<AuthResponse>('/auth/password', { method: 'POST', body: { currentPassword, newPassword } })
}

export function fetchTwoFactor(signal?: AbortSignal): Promise<TwoFactorStatus> {
  return apiRequest<TwoFactorStatus>('/auth/two-factor', { signal })
}

export function setUpTwoFactor(password: string): Promise<TwoFactorSetup> {
  return apiRequest<TwoFactorSetup>('/auth/two-factor/setup', { method: 'POST', body: { password } })
}

export function enableTwoFactor(code: string): Promise<{ session: AuthResponse; recoveryCodes: string[] }> {
  return apiRequest('/auth/two-factor/enable', { method: 'POST', body: { code } })
}

export function disableTwoFactor(password: string, code: string): Promise<AuthResponse> {
  return apiRequest<AuthResponse>('/auth/two-factor/disable', { method: 'POST', body: { password, code } })
}

export function renewRecoveryCodes(password: string, code: string): Promise<{ recoveryCodes: string[] }> {
  return apiRequest('/auth/two-factor/recovery-codes', { method: 'POST', body: { password, code } })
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
