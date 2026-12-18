import type { StatsOverview } from '../../api/stats'
import { plural } from '../../lib/stats'
import { StatTile } from './StatTile'

/** "Due" and "Streak" look the same on the dashboard and on the statistics page. */
export function DueTile({ due }: { due: StatsOverview['due'] }) {
  return <StatTile label="Due today" value={due.today} note={`${due.reviews} to review, ${due.newCards} new · ${due.thisWeek} to review this week`} />
}

export function StreakTile({ streak }: { streak: StatsOverview['streak'] }) {
  const note = streak.current > 0 && !streak.studiedToday ? 'Review a card today to keep it' : `Longest: ${plural(streak.longest, 'day')}`
  return <StatTile label="Streak" value={plural(streak.current, 'day')} note={note} />
}
