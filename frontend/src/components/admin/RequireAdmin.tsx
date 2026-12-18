import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { useAuth } from '../../hooks/useAuth'
import { buttonClass } from '../../lib/ui'
import { EmptyState } from '../StatePanels'

/** Keeps students out of the administration pages. Only a courtesy: the server refuses them everything anyway. */
export function RequireAdmin({ children }: { children: ReactNode }) {
  const { user } = useAuth()
  if (user?.role === 'Admin' && user.mustSetUpTwoFactor) {
    return (
      <EmptyState
        title="Turn on two-factor sign-in first"
        text="The administration opens only for administrators who sign in with a password and a code."
        action={
          <Link to="/account" className={buttonClass('primary')}>
            Open account settings
          </Link>
        }
      />
    )
  }
  if (user?.role === 'Admin') return children
  return (
    <EmptyState
      title="For administrators only"
      text="Your account has no access to this area."
      action={
        <Link to="/" className={buttonClass('primary')}>
          Back to home
        </Link>
      }
    />
  )
}
