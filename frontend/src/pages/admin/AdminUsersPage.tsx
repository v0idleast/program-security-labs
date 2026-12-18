import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { adminKeys, fetchUsers, resetTwoFactor, setUserBlocked, setUserQuota, type AdminUser } from '../../api/admin'
import { AiLimitDialog } from '../../components/admin/AiLimitDialog'
import { Pagination } from '../../components/admin/Pagination'
import { Pill } from '../../components/admin/Pill'
import { ConfirmDialog } from '../../components/ConfirmDialog'
import { FormAlert } from '../../components/forms/FormAlert'
import { EmptyState, ErrorState, LoadingState } from '../../components/StatePanels'
import { useDebounced } from '../../hooks/useDebounced'
import { useFilters } from '../../hooks/useFilters'
import { buttonClass, cardSurface, errorMessage, filterField } from '../../lib/ui'

const dateFormat = new Intl.DateTimeFormat('en-GB', { dateStyle: 'medium' })

type Dialog = { type: 'block' | 'limit' | 'twoFactor'; user: AdminUser } | null

/** Accounts (`/admin/users?blocked=&role=&page=`). */
export function AdminUsersPage() {
  const queryClient = useQueryClient()
  const { get, set, page } = useFilters()
  const [typed, setTyped] = useState('')
  const search = useDebounced(typed.trim())
  const [dialog, setDialog] = useState<Dialog>(null)

  const query = { search, blocked: get('blocked'), role: get('role'), page }
  const users = useQuery({ queryKey: adminKeys.users(query), queryFn: ({ signal }) => fetchUsers(query, signal), placeholderData: keepPreviousData })

  const refresh = () => queryClient.invalidateQueries({ queryKey: adminKeys.all })
  const unblock = useMutation({ mutationFn: (user: AdminUser) => setUserBlocked(user.id, false), onSettled: refresh })

  return (
    <div className="space-y-4">
      <div role="search" className="flex flex-col gap-2 sm:flex-row">
        <input
          type="search"
          aria-label="Search accounts"
          placeholder="Search by name or email"
          maxLength={100}
          value={typed}
          onChange={(e) => {
            setTyped(e.target.value)
            set('page', null)
          }}
          className={`${filterField} sm:flex-1`}
        />
        <div className="grid grid-cols-2 gap-2">
          <select aria-label="Status" value={get('blocked')} onChange={(e) => set('blocked', e.target.value)} className={filterField}>
            <option value="">Any status</option>
            <option value="false">Active</option>
            <option value="true">Blocked</option>
          </select>
          <select aria-label="Role" value={get('role')} onChange={(e) => set('role', e.target.value)} className={filterField}>
            <option value="">Any role</option>
            <option value="Student">Students</option>
            <option value="Admin">Administrators</option>
          </select>
        </div>
      </div>

      {unblock.isError && <FormAlert message={errorMessage(unblock.error, 'The account could not be unblocked. Please try again.')} />}
      {users.isPending && <LoadingState label="Loading accounts…" />}
      {users.isError && <ErrorState message="Could not load the accounts." onRetry={() => users.refetch()} />}
      {users.data?.items.length === 0 && <EmptyState title="No accounts found" text="Try another search or filter." />}
      {users.data && users.data.items.length > 0 && (
        <ul aria-label="Accounts" className={`${cardSurface} divide-y divide-slate-200 dark:divide-slate-800`}>
          {users.data.items.map((user) => (
            <li key={user.id}>
              <UserRow user={user} busy={unblock.isPending} onBlock={() => setDialog({ type: 'block', user })} onUnblock={() => unblock.mutate(user)} onLimit={() => setDialog({ type: 'limit', user })} onResetTwoFactor={() => setDialog({ type: 'twoFactor', user })} />
            </li>
          ))}
        </ul>
      )}
      {users.data && <Pagination {...users.data} noun={['account', 'accounts']} onChange={(next) => set('page', next > 1 ? String(next) : null)} />}

      {dialog?.type === 'block' && (
        <ConfirmDialog
          title={`Block ${dialog.user.displayName}?`}
          description={`${dialog.user.email} is signed out everywhere at once and cannot sign in again until you unblock the account. Card generation is cancelled, and decks shared with groups are hidden until then. Nothing is deleted.`}
          confirmLabel="Block account"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await setUserBlocked(dialog.user.id, true)
            await refresh()
          }}
        />
      )}
      {dialog?.type === 'twoFactor' && (
        <ConfirmDialog
          title={`Reset two-factor sign-in of ${dialog.user.displayName}?`}
          description={`Only do this when you are sure that ${dialog.user.email} really lost the phone and the recovery codes. Their sessions end, and until they turn it on again the password alone is enough.`}
          confirmLabel="Reset"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await resetTwoFactor(dialog.user.id)
            await refresh()
          }}
        />
      )}
      {dialog?.type === 'limit' && (
        <AiLimitDialog
          user={dialog.user}
          onClose={() => setDialog(null)}
          onSubmit={async (quota) => {
            await setUserQuota(dialog.user.id, quota)
            await refresh()
          }}
        />
      )}
    </div>
  )
}

interface UserRowProps {
  user: AdminUser
  busy: boolean
  onBlock: () => void
  onUnblock: () => void
  onLimit: () => void
  onResetTwoFactor: () => void
}

function UserRow({ user, busy, onBlock, onUnblock, onLimit, onResetTwoFactor }: UserRowProps) {
  return (
    <article aria-label={user.displayName} className="flex flex-col gap-3 px-4 py-3 md:flex-row md:items-center">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="min-w-0 font-medium break-words">{user.displayName}</h2>
          {user.role === 'Admin' && <Pill tone="admin">Administrator</Pill>}
          {user.isSelf && <Pill tone="neutral">You</Pill>}
          {user.twoFactorEnabled && <Pill tone="neutral">Two-factor</Pill>}
          {user.isBlocked && <Pill tone="bad">Blocked</Pill>}
        </div>
        <p className="text-sm break-all text-slate-600 dark:text-slate-400">{user.email}</p>
        <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
          Joined {dateFormat.format(new Date(user.createdAt))} · AI cards today: {user.aiCardsToday} of {user.effectiveAiQuota}
          {user.dailyAiQuota === null ? ' (default limit)' : ' (own limit)'}
        </p>
      </div>
      <div className="flex shrink-0 flex-wrap gap-2">
        <Link to={`/admin/audit?user=${user.id}`} className={buttonClass('ghost', 'sm')} aria-label={`Activity of ${user.displayName}`}>
          Activity
        </Link>
        <button type="button" className={buttonClass('secondary', 'sm')} onClick={onLimit} aria-label={`AI limit of ${user.displayName}`}>
          AI limit
        </button>
        {user.twoFactorEnabled && !user.isSelf && (
          <button type="button" className={buttonClass('secondary', 'sm')} onClick={onResetTwoFactor} aria-label={`Reset two-factor sign-in of ${user.displayName}`}>
            Reset two-factor
          </button>
        )}
        {!user.isSelf &&
          (user.isBlocked ? (
            <button type="button" className={buttonClass('secondary', 'sm')} disabled={busy} onClick={onUnblock} aria-label={`Unblock ${user.displayName}`}>
              Unblock
            </button>
          ) : (
            <button type="button" className={buttonClass('secondary', 'sm')} onClick={onBlock} aria-label={`Block ${user.displayName}`}>
              Block
            </button>
          ))}
      </div>
    </article>
  )
}
