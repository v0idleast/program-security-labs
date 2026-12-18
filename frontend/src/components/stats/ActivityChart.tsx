import type { DayActivity } from '../../api/stats'
import { activityBars } from '../../lib/stats'
import { StackedBars } from './StackedBars'

const series = [
  { key: 'remembered', label: 'Remembered', color: 'var(--chart-1)' },
  { key: 'forgotten', label: 'Forgotten', color: 'var(--chart-2)' },
] as const

/** Reviews per day (or week), split into remembered and forgotten. */
export function ActivityChart({ days }: { days: DayActivity[] }) {
  return <StackedBars title="reviews over time" bars={activityBars(days)} series={series} totalLabel="Reviews" />
}
