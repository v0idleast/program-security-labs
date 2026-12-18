import { useQuery } from '@tanstack/react-query'
import { fetchLeaderboard, groupKeys } from '../../api/groups'
import { plural } from '../../lib/stats'
import { ErrorState, LoadingState } from '../StatePanels'
import { DataTable } from '../stats/DataTable'
import { NothingYet, StatsSection } from '../stats/StatsSection'

export function LeaderboardPanel({ groupId }: { groupId: string }) {
  const board = useQuery({ queryKey: groupKeys.leaderboard(groupId), queryFn: ({ signal }) => fetchLeaderboard(groupId, signal) })
  const idle = board.data?.entries.every((e) => e.reviews === 0)

  return (
    <StatsSection title="Leaderboard" hint="Reviews since Monday in all decks, then streak. Days are in UTC.">
      {board.isPending && <LoadingState label="Loading leaderboard…" />}
      {board.isError && <ErrorState message="Could not load the leaderboard." onRetry={() => board.refetch()} />}
      {idle && <NothingYet>Nobody has reviewed cards this week yet.</NothingYet>}
      {board.data && (
        <DataTable
          caption="Leaderboard"
          head={['Member', 'Reviews', 'Streak']}
          rows={board.data.entries.map((e) => ({
            key: e.userId,
            cells: [
              <span key="name" className={e.isMe ? 'font-semibold' : ''}>
                <span className="mr-2 inline-block min-w-5 text-slate-500 tabular-nums dark:text-slate-400">{e.rank}.</span>
                {e.displayName}
                {e.isMe && ' (you)'}
              </span>,
              e.reviews,
              plural(e.streak, 'day'),
            ],
          }))}
        />
      )}
    </StatsSection>
  )
}
