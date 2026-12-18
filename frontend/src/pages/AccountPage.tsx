import { useQuery } from '@tanstack/react-query'
import { fetchMe } from '../api/auth'
import { PasswordSection } from '../components/account/PasswordSection'
import { TwoFactorSection } from '../components/account/TwoFactorSection'
import { Spinner } from '../components/Spinner'

const dateFormat = new Intl.DateTimeFormat('en', { dateStyle: 'long' })

export function AccountPage() {
  const { data: user, isPending, isError } = useQuery({ queryKey: ['me'], queryFn: ({ signal }) => fetchMe(signal) })

  return (
    <div className="mx-auto max-w-2xl space-y-6">
      <h1 className="text-2xl font-bold tracking-tight">Account</h1>

      {isPending && (
        <p role="status" className="flex items-center gap-2 text-sm text-slate-500 dark:text-slate-400">
          <Spinner /> Loading profile…
        </p>
      )}
      {isError && <p className="text-sm text-red-600 dark:text-red-400">Could not load your profile.</p>}

      {user && (
        <section className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
          <div className="flex items-center gap-4 border-b border-slate-200 p-5 dark:border-slate-800">
            <span
              aria-hidden="true"
              className="inline-flex size-12 shrink-0 items-center justify-center rounded-full bg-indigo-100 text-lg font-semibold text-indigo-700 dark:bg-indigo-500/20 dark:text-indigo-300"
            >
              {user.displayName.charAt(0).toUpperCase()}
            </span>
            <div className="min-w-0">
              <p className="truncate font-semibold">{user.displayName}</p>
              <p className="truncate text-sm text-slate-600 dark:text-slate-400">{user.email}</p>
            </div>
          </div>
          <dl className="grid gap-4 p-5 text-sm sm:grid-cols-2">
            <div>
              <dt className="text-slate-500 dark:text-slate-400">Role</dt>
              <dd className="mt-0.5 font-medium">{user.role}</dd>
            </div>
            <div>
              <dt className="text-slate-500 dark:text-slate-400">Member since</dt>
              <dd className="mt-0.5 font-medium">{dateFormat.format(new Date(user.createdAt))}</dd>
            </div>
          </dl>
        </section>
      )}
      {user && <TwoFactorSection />}
      {user && <PasswordSection />}
    </div>
  )
}
