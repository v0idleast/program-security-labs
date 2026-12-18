import { Link, NavLink, useNavigate } from 'react-router'
import { useAuth } from '../hooks/useAuth'

/** Right side of the header: sign-in links for guests, name and sign-out for users. */
export function UserMenu() {
  const { status, user, logout } = useAuth()
  const navigate = useNavigate()

  if (status === 'loading') {
    return <span className="h-8 w-20 animate-pulse rounded-md bg-slate-100 dark:bg-slate-800" aria-hidden="true" />
  }

  if (!user) {
    return (
      <div className="flex shrink-0 items-center gap-1.5">
        <Link
          to="/login"
          className="rounded-md px-3 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800"
        >
          Log in
        </Link>
        <Link
          to="/register"
          className="hidden rounded-md bg-indigo-600 px-3 py-1.5 text-sm font-medium text-white hover:bg-indigo-500 sm:inline-block dark:bg-indigo-500 dark:hover:bg-indigo-400"
        >
          Sign up
        </Link>
      </div>
    )
  }

  return (
    <div className="flex shrink-0 items-center gap-1.5">
      {user.role === 'Admin' && (
        <NavLink
          to="/admin"
          className={({ isActive }) =>
            `rounded-md border px-2 py-1 text-sm font-medium transition ${
              isActive
                ? 'border-indigo-600 bg-indigo-600 text-white dark:border-indigo-500 dark:bg-indigo-500'
                : 'border-indigo-300 text-indigo-700 hover:bg-indigo-50 dark:border-indigo-500/50 dark:text-indigo-300 dark:hover:bg-indigo-500/15'
            }`
          }
        >
          Admin
        </NavLink>
      )}
      <NavLink
        to="/account"
        title={user.email}
        className="flex max-w-40 items-center gap-2 rounded-md px-2 py-1.5 text-sm font-medium text-slate-700 hover:bg-slate-100 dark:text-slate-200 dark:hover:bg-slate-800"
      >
        <span
          aria-hidden="true"
          className="inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-indigo-100 text-xs font-semibold text-indigo-700 dark:bg-indigo-500/20 dark:text-indigo-300"
        >
          {user.displayName.charAt(0).toUpperCase()}
        </span>
        <span className="hidden truncate lg:inline">{user.displayName}</span>
        <span className="sr-only lg:hidden">Account</span>
      </NavLink>
      <button
        type="button"
        onClick={async () => {
          await logout()
          navigate('/', { replace: true })
        }}
        className="rounded-md px-3 py-1.5 text-sm font-medium text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
      >
        Sign out
      </button>
    </div>
  )
}
