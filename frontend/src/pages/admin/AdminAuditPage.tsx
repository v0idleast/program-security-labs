import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { adminKeys, auditActions, fetchAudit, fetchUser, type AuditEntry } from '../../api/admin'
import { Pagination } from '../../components/admin/Pagination'
import { Pill } from '../../components/admin/Pill'
import { EmptyState, ErrorState, LoadingState } from '../../components/StatePanels'
import { useFilters } from '../../hooks/useFilters'
import { actionLabels, actorName, targetName } from '../../lib/admin'
import { formatDateTime } from '../../lib/quiz'
import { buttonClass, cardSurface, filterField } from '../../lib/ui'

/** Audit log (`/admin/audit?action=&outcome=&user=&from=&to=&page=`). */
export function AdminAuditPage() {
  const { get, set, page } = useFilters()
  const userId = get('user')
  const query = { action: get('action'), outcome: get('outcome'), userId, from: get('from'), to: get('to'), page }
  const audit = useQuery({ queryKey: adminKeys.audit(query), queryFn: ({ signal }) => fetchAudit(query, signal), placeholderData: keepPreviousData })
  const user = useQuery({ queryKey: adminKeys.user(userId), queryFn: ({ signal }) => fetchUser(userId, signal), enabled: userId !== '' })

  return (
    <div className="space-y-4">
      <div role="search" aria-label="Filter the audit log" className="grid grid-cols-2 gap-2 lg:grid-cols-4">
        <select aria-label="Action" value={get('action')} onChange={(e) => set('action', e.target.value)} className={filterField}>
          <option value="">Any action</option>
          {auditActions.map((action) => (
            <option key={action} value={action}>
              {actionLabels[action]}
            </option>
          ))}
        </select>
        <select aria-label="Outcome" value={get('outcome')} onChange={(e) => set('outcome', e.target.value)} className={filterField}>
          <option value="">Any outcome</option>
          <option value="Success">Done</option>
          <option value="Denied">Refused</option>
        </select>
        <label className="flex min-w-0 items-center gap-2 text-sm text-slate-600 dark:text-slate-400">
          From
          <input type="date" value={get('from')} onChange={(e) => set('from', e.target.value)} className={`${filterField} min-w-0 flex-1`} />
        </label>
        <label className="flex min-w-0 items-center gap-2 text-sm text-slate-600 dark:text-slate-400">
          To
          <input type="date" value={get('to')} onChange={(e) => set('to', e.target.value)} className={`${filterField} min-w-0 flex-1`} />
        </label>
      </div>
      {userId && (
        <p className="flex flex-wrap items-center gap-2 text-sm">
          Only entries about <strong>{user.data?.displayName ?? 'one account'}</strong>
          <button type="button" className={buttonClass('secondary', 'sm')} onClick={() => set('user', null)}>
            Show all accounts
          </button>
        </p>
      )}

      {audit.isPending && <LoadingState label="Loading the audit log…" />}
      {audit.isError && <ErrorState message="Could not load the audit log." onRetry={() => audit.refetch()} />}
      {audit.data?.items.length === 0 && <EmptyState title="No entries" text="Nothing that matches these filters has been recorded." />}
      {audit.data && audit.data.items.length > 0 && (
        <ol aria-label="Audit log" className={`${cardSurface} divide-y divide-slate-200 dark:divide-slate-800`}>
          {audit.data.items.map((entry) => (
            <li key={entry.id}>
              <EntryRow entry={entry} />
            </li>
          ))}
        </ol>
      )}
      {audit.data && <Pagination {...audit.data} noun={['entry', 'entries']} onChange={(next) => set('page', next > 1 ? String(next) : null)} />}
      <p className="text-xs text-slate-500 dark:text-slate-400">
        Times are in your time zone, date filters in UTC. Entries cannot be changed or deleted and contain no passwords, deck titles or card texts.
      </p>
    </div>
  )
}

function EntryRow({ entry }: { entry: AuditEntry }) {
  const own = entry.actor !== null && entry.actor.id === entry.targetUser?.id
  return (
    <div className="flex flex-col gap-1 px-4 py-3 text-sm sm:flex-row sm:gap-4">
      <time dateTime={entry.timestamp} className="shrink-0 text-xs text-slate-500 tabular-nums sm:w-36 sm:pt-0.5 dark:text-slate-400">
        {formatDateTime(entry.timestamp)}
      </time>
      <div className="min-w-0 flex-1">
        <p className="flex flex-wrap items-center gap-2">
          <span className="font-medium">{actionLabels[entry.action]}</span>
          <Pill tone={entry.outcome === 'Success' ? 'good' : 'bad'}>{entry.outcome === 'Success' ? 'Done' : 'Refused'}</Pill>
        </p>
        <p className="break-words text-slate-600 dark:text-slate-400">
          {own ? (
            actorName(entry)
          ) : (
            <>
              {actorName(entry)} <span aria-label="to">→</span> {targetName(entry)}
            </>
          )}
        </p>
        {entry.details && <p className="break-words text-slate-600 dark:text-slate-400">{entry.details}</p>}
      </div>
    </div>
  )
}
