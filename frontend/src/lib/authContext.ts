import { createContext } from 'react'
import type { AuthResponse, LoginRequest, RegisterRequest, TwoFactorChallenge, User } from '../api/auth'

export type AuthStatus = 'loading' | 'authenticated' | 'anonymous'

export interface AuthContextValue {
  status: AuthStatus
  user: User | null
  /** Resolves with a challenge when the password was right but a code is needed too; nobody is signed in yet then. */
  login: (request: LoginRequest) => Promise<TwoFactorChallenge | null>
  loginWithCode: (challenge: TwoFactorChallenge, code: string) => Promise<void>
  /** Goes on with the session that replaced the present one after a change of password or second factor. */
  continueWith: (session: AuthResponse) => void
  register: (request: RegisterRequest) => Promise<void>
  logout: () => Promise<void>
}

export const AuthContext = createContext<AuthContextValue | null>(null)
