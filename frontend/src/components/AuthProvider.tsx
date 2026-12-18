import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import * as authApi from '../api/auth'
import { setAccessToken, setRefreshHandler } from '../api/client'
import { AuthContext, type AuthContextValue, type AuthStatus } from '../lib/authContext'

/** Holds the signed-in user, restores the session from the refresh cookie on load, refreshes on 401. */
export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<authApi.User | null>(null)
  // Bumped by every explicit login/register/logout, so a refresh that started earlier cannot
  // overwrite the newer session when it finishes late.
  const sessionVersion = useRef(0)

  const applySession = useCallback((session: authApi.AuthResponse | null) => {
    setAccessToken(session?.accessToken ?? null)
    setUser(session?.user ?? null)
    setStatus(session ? 'authenticated' : 'anonymous')
  }, [])

  useEffect(() => {
    const refresh = async () => {
      const startedAt = sessionVersion.current
      let session: authApi.AuthResponse | null
      try {
        session = await authApi.refreshSession()
      } catch {
        // The server cannot be reached or is restarting. That does not end the session: whoever is signed in stays so and can try again.
        if (startedAt === sessionVersion.current) setStatus((s) => (s === 'loading' ? 'anonymous' : s))
        return null
      }
      if (startedAt !== sessionVersion.current) return null
      applySession(session)
      return session?.accessToken ?? null
    }
    setRefreshHandler(refresh)
    void refresh()
    return () => setRefreshHandler(null)
  }, [applySession])

  const startSession = useCallback(
    (session: authApi.AuthResponse | null) => {
      sessionVersion.current++
      queryClient.clear() // nothing of an earlier account may stay on screen
      applySession(session)
    },
    [applySession, queryClient],
  )

  const login = useCallback(
    async (request: authApi.LoginRequest) => {
      const answer = await authApi.login(request)
      if ('challengeToken' in answer) return answer
      startSession(answer)
      return null
    },
    [startSession],
  )

  const loginWithCode = useCallback(
    async (challenge: authApi.TwoFactorChallenge, code: string) => startSession(await authApi.loginWithCode(challenge.challengeToken, code)),
    [startSession],
  )

  // The same person goes on, so what is on the screen stays.
  const continueWith = useCallback(
    (session: authApi.AuthResponse) => {
      sessionVersion.current++
      applySession(session)
    },
    [applySession],
  )

  const register = useCallback(
    async (request: authApi.RegisterRequest) => startSession(await authApi.register(request)),
    [startSession],
  )

  const logout = useCallback(async () => {
    try {
      await authApi.logout()
    } finally {
      startSession(null)
    }
  }, [startSession])

  const value = useMemo<AuthContextValue>(
    () => ({ status, user, login, loginWithCode, continueWith, register, logout }),
    [status, user, login, loginWithCode, continueWith, register, logout],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
