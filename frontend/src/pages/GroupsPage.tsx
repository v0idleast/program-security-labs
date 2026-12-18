import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { createGroup, fetchGroups, groupKeys, joinGroup, type Group } from '../api/groups'
import { GroupFieldDialog } from '../components/groups/GroupFieldDialog'
import { RoleBadge } from '../components/groups/RoleBadge'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { validateGroupName, validateJoinCode } from '../lib/groups'
import { plural } from '../lib/stats'
import { buttonClass, cardSurface } from '../lib/ui'

const visibility = 'Other members see your name, how many cards you reviewed this week and your streak.'

export function GroupsPage() {
  const [dialog, setDialog] = useState<'create' | 'join' | null>(null)
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const groups = useQuery({ queryKey: groupKeys.list, queryFn: ({ signal }) => fetchGroups(signal) })

  async function open(group: Group) {
    queryClient.setQueryData(groupKeys.detail(group.id), group)
    await queryClient.invalidateQueries({ queryKey: groupKeys.list })
    navigate(`/groups/${group.id}`)
  }

  const actions = (
    <div className="flex flex-wrap justify-center gap-2">
      <button type="button" className={buttonClass('secondary')} onClick={() => setDialog('join')}>
        Join with a code
      </button>
      <button type="button" className={buttonClass('primary')} onClick={() => setDialog('create')}>
        New group
      </button>
    </div>
  )

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Groups</h1>
          <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">Share decks with classmates and study your own copies of theirs.</p>
        </div>
        {groups.data && groups.data.length > 0 && actions}
      </div>

      {groups.isPending && <LoadingState label="Loading groups…" />}
      {groups.isError && <ErrorState message="Could not load your groups." onRetry={() => groups.refetch()} />}
      {groups.data?.length === 0 && (
        <EmptyState title="No groups yet" text="Create a group and invite others, or join one with the code you got from its owner." action={actions} />
      )}
      {groups.data && groups.data.length > 0 && (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {groups.data.map((group) => (
            <li key={group.id}>
              <Link
                to={`/groups/${group.id}`}
                className={`${cardSurface} group flex h-full flex-col gap-3 p-5 transition hover:border-indigo-300 hover:shadow-md focus-visible:outline-2 focus-visible:outline-indigo-500 dark:hover:border-indigo-500/50`}
              >
                <div className="flex items-start justify-between gap-2">
                  <h2 className="min-w-0 font-semibold break-words group-hover:text-indigo-700 dark:group-hover:text-indigo-300">{group.name}</h2>
                  <RoleBadge role={group.role} />
                </div>
                <p className="mt-auto text-sm text-slate-500 dark:text-slate-400">
                  {plural(group.memberCount, 'member')} · {plural(group.deckCount, 'shared deck')}
                </p>
              </Link>
            </li>
          ))}
        </ul>
      )}

      {dialog === 'create' && (
        <GroupFieldDialog
          title="New group"
          description={`You will get a code to invite others. ${visibility}`}
          label="Name"
          field="name"
          submitLabel="Create group"
          validate={validateGroupName}
          onSubmit={async (name) => open(await createGroup(name))}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog === 'join' && (
        <GroupFieldDialog
          title="Join a group"
          description={visibility}
          label="Join code"
          field="code"
          submitLabel="Join group"
          validate={validateJoinCode}
          onSubmit={async (code) => open(await joinGroup(code))}
          onClose={() => setDialog(null)}
        />
      )}
    </div>
  )
}
