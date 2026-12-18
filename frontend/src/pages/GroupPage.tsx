import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError } from '../api/client'
import { deckKeys } from '../api/decks'
import {
  deleteGroup,
  fetchGroup,
  groupKeys,
  leaveGroup,
  removeMember,
  renameGroup,
  replaceJoinCode,
  shareDeck,
  unshareDeck,
  type Group,
  type GroupMember,
  type SharedDeck,
} from '../api/groups'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { FormAlert } from '../components/forms/FormAlert'
import { GroupFieldDialog } from '../components/groups/GroupFieldDialog'
import { GroupUnavailable } from '../components/groups/GroupUnavailable'
import { InvitePanel } from '../components/groups/InvitePanel'
import { LeaderboardPanel } from '../components/groups/LeaderboardPanel'
import { RoleBadge } from '../components/groups/RoleBadge'
import { ShareDeckDialog } from '../components/groups/ShareDeckDialog'
import { SharedDeckItem } from '../components/groups/SharedDeckItem'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { StatsSection } from '../components/stats/StatsSection'
import { useAuth } from '../hooks/useAuth'
import { useCopyDeck } from '../hooks/useCopyDeck'
import { validateGroupName } from '../lib/groups'
import { plural } from '../lib/stats'
import { buttonClass, errorMessage } from '../lib/ui'

type Dialog =
  | { type: 'rename' | 'share' | 'new-code' | 'leave' | 'delete' }
  | { type: 'remove'; member: GroupMember }
  | { type: 'unshare'; deck: SharedDeck }
  | null

const dangerLink = buttonClass('dangerGhost', 'sm')

export function GroupPage() {
  const { groupId = '' } = useParams()
  const group = useQuery({
    queryKey: groupKeys.detail(groupId),
    queryFn: ({ signal }) => fetchGroup(groupId, signal),
    refetchOnWindowFocus: true, // other members change it too
  })

  if (group.isPending) return <LoadingState label="Loading group…" />
  if (group.isError) {
    return group.error instanceof ApiError && group.error.status === 404 ? (
      <GroupUnavailable
        title="You cannot open this group"
        text="It was deleted, or you are not a member (any more). Copies you made of its decks are still in your library."
        backTo="/groups"
        backLabel="My groups"
      />
    ) : (
      <ErrorState message="Could not load this group." onRetry={() => group.refetch()} />
    )
  }
  return <GroupView group={group.data} />
}

function GroupView({ group }: { group: Group }) {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const copy = useCopyDeck()
  const [dialog, setDialog] = useState<Dialog>(null)
  const isOwner = group.role === 'Owner'
  const close = () => setDialog(null)

  /** Runs a change and shows the group as it is afterwards, also when the change failed because somebody else was faster. */
  async function change(request: Promise<Group>) {
    try {
      queryClient.setQueryData(groupKeys.detail(group.id), await request)
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) throw new ApiError(404, { detail: 'This has just been changed by somebody else.' })
      throw error
    } finally {
      await Promise.all([groupKeys.all, deckKeys.all].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
    }
  }

  /** After leaving or deleting the group. */
  async function exit(request: Promise<void>) {
    await request
    navigate('/groups', { replace: true })
    await Promise.all([groupKeys.list, deckKeys.all].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
    queryClient.removeQueries({ queryKey: groupKeys.detail(group.id) }) // last, when no page asks for it any more
  }

  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to="/groups" className="text-indigo-600 hover:underline dark:text-indigo-400">
          ← All groups
        </Link>
      </nav>

      <header className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="min-w-0 text-2xl font-bold tracking-tight break-words">{group.name}</h1>
            <RoleBadge role={group.role} />
          </div>
          <p className="text-sm text-slate-600 dark:text-slate-400">
            {isOwner ? 'You manage this group: invite and remove members, stop sharing of any deck.' : 'You can share your own decks and copy shared ones.'}
          </p>
        </div>
        <div className="flex shrink-0 flex-wrap gap-2">
          {isOwner ? (
            <>
              <button type="button" className={buttonClass('secondary')} onClick={() => setDialog({ type: 'rename' })}>
                Rename
              </button>
              <button
                type="button"
                className={buttonClass('dangerGhost')}
                onClick={() => setDialog({ type: 'delete' })}
              >
                Delete group
              </button>
            </>
          ) : (
            <button type="button" className={buttonClass('secondary')} onClick={() => setDialog({ type: 'leave' })}>
              Leave group
            </button>
          )}
        </div>
      </header>

      {group.joinCode && <InvitePanel joinCode={group.joinCode} onReplace={() => setDialog({ type: 'new-code' })} />}

      <section aria-labelledby="decks-title" className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 id="decks-title" className="text-lg font-semibold">
            Shared decks
          </h2>
          <button type="button" className={buttonClass('primary')} onClick={() => setDialog({ type: 'share' })}>
            Share a deck
          </button>
        </div>
        {copy.isError && <FormAlert message={errorMessage(copy.error, 'The deck could not be copied. Please try again.')} />}
        {group.decks.length === 0 ? (
          <EmptyState title="No shared decks" text="Share one of your decks so that other members can copy and study it." />
        ) : (
          <ul className="space-y-3">
            {group.decks.map((deck) => (
              <li key={deck.deckId}>
                <SharedDeckItem
                  groupId={group.id}
                  deck={deck}
                  canUnshare={isOwner || deck.isMine}
                  busy={copy.isPending}
                  onCopy={() => copy.mutate(deck.deckId)}
                  onUnshare={() => setDialog({ type: 'unshare', deck })}
                />
              </li>
            ))}
          </ul>
        )}
      </section>

      <div className="grid items-start gap-6 lg:grid-cols-2">
        <LeaderboardPanel groupId={group.id} />
        <StatsSection title="Members" hint={plural(group.members.length, 'member')}>
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {group.members.map((member) => (
              <li key={member.userId} className="flex min-h-12 items-center gap-2 py-2 text-sm">
                <span className="min-w-0 flex-1 break-words">
                  {member.displayName}
                  {member.userId === user?.id && ' (you)'}
                </span>
                <RoleBadge role={member.role} />
                {isOwner && member.role === 'Member' && (
                  <button type="button" className={dangerLink} aria-label={`Remove ${member.displayName}`} onClick={() => setDialog({ type: 'remove', member })}>
                    Remove
                  </button>
                )}
              </li>
            ))}
          </ul>
        </StatsSection>
      </div>

      {dialog?.type === 'rename' && (
        <GroupFieldDialog
          title="Rename group"
          label="Name"
          field="name"
          initialValue={group.name}
          submitLabel="Save"
          validate={validateGroupName}
          onSubmit={(name) => change(renameGroup(group.id, name))}
          onClose={close}
        />
      )}
      {dialog?.type === 'share' && (
        <ShareDeckDialog
          groupName={group.name}
          sharedDeckIds={group.decks.map((d) => d.deckId)}
          onShare={(deckId) => change(shareDeck(group.id, deckId))}
          onClose={close}
        />
      )}
      {dialog?.type === 'new-code' && (
        <ConfirmDialog
          title="Replace the join code?"
          description="The current code stops working. Members stay in the group."
          confirmLabel="Replace code"
          onConfirm={() => change(replaceJoinCode(group.id))}
          onClose={close}
        />
      )}
      {dialog?.type === 'unshare' && (
        <ConfirmDialog
          title={`Stop sharing “${dialog.deck.title}”?`}
          description="Members can no longer see it here. Copies they already made stay with them."
          confirmLabel="Stop sharing"
          onConfirm={() => change(unshareDeck(group.id, dialog.deck.deckId))}
          onClose={close}
        />
      )}
      {dialog?.type === 'remove' && (
        <ConfirmDialog
          title={`Remove ${dialog.member.displayName}?`}
          description="They lose access, the decks they shared here are no longer shared, and the join code is replaced so they cannot come back with the old one."
          confirmLabel="Remove member"
          onConfirm={() => change(removeMember(group.id, dialog.member.userId))}
          onClose={close}
        />
      )}
      {dialog?.type === 'leave' && (
        <ConfirmDialog
          title={`Leave “${group.name}”?`}
          description="The decks you shared here are no longer shared. Copies you made stay in your library."
          confirmLabel="Leave group"
          onConfirm={() => exit(leaveGroup(group.id))}
          onClose={close}
        />
      )}
      {dialog?.type === 'delete' && (
        <ConfirmDialog
          title={`Delete “${group.name}”?`}
          description="All members lose access to the group. Nobody loses decks or copies."
          confirmLabel="Delete group"
          onConfirm={() => exit(deleteGroup(group.id))}
          onClose={close}
        />
      )}
    </div>
  )
}
