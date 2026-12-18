import { useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { fetchHeatmap, statsKeys, type Heatmap } from '../../api/stats'
import { formatDay, heatLevel, heatLevels, heatmapWeeks, parseDay, plural, type HeatCell } from '../../lib/stats'
import { ErrorState, LoadingState } from '../StatePanels'
import { StatsSection } from './StatsSection'

const CELL = 12
const STEP = 15
const LEFT = 30
const TOP = 16
const weekdays = ['Mon', '', 'Wed', '', 'Fri', '', '']

/** Reviews per day for the last 26 weeks. */
export function ReviewHeatmap({ deckId = null }: { deckId?: string | null }) {
  const heatmap = useQuery({ queryKey: statsKeys.heatmap(deckId), queryFn: ({ signal }) => fetchHeatmap(deckId, signal) })
  return (
    <StatsSection title="Review calendar" hint="Reviews per day over the last 26 weeks.">
      {heatmap.isPending && <LoadingState label="Loading calendar…" />}
      {heatmap.isError && <ErrorState message="Could not load the calendar." onRetry={() => heatmap.refetch()} />}
      {heatmap.data && <Grid heatmap={heatmap.data} />}
    </StatsSection>
  )
}

function Grid({ heatmap }: { heatmap: Heatmap }) {
  const [active, setActive] = useState<HeatCell | null>(null)
  const weeks = heatmapWeeks(heatmap)
  const total = heatmap.days.reduce((sum, d) => sum + d.reviews, 0)
  const summary = `${plural(total, 'review')} on ${plural(heatmap.days.length, 'day')}`
  const monthOf = (week: (HeatCell | null)[]) => {
    const cell = week.find((c) => c !== null)
    return cell ? parseDay(cell.date).toLocaleDateString('en-GB', { month: 'short' }) : ''
  }
  // The label of a month starting in the next column would overlap this one.
  const months = weeks.map(monthOf).map((m, i, all) => (m !== all[i - 1] && m === (all[i + 1] ?? m) ? m : ''))

  return (
    <div className="space-y-3">
      {/* Scrolled to the newest week on narrow screens: rtl only moves the start of the scroll area. */}
      <div className="overflow-x-auto" dir="rtl" tabIndex={0} role="group" aria-label="Calendar, scrolls sideways on small screens">
        <div dir="ltr" className="mr-auto w-fit">
          <svg
            role="img"
            aria-label={`Review calendar: ${summary}.`}
            width={LEFT + weeks.length * STEP + 10}
            height={TOP + 7 * STEP}
            className="max-w-none fill-[var(--chart-ink)] text-[10px]"
            onMouseLeave={() => setActive(null)}
          >
            {months.map((label, i) => (
              <text key={i} x={LEFT + i * STEP} y={10}>
                {label}
              </text>
            ))}
            {weekdays.map((label, i) => (
              <text key={i} x={0} y={TOP + i * STEP + 10}>
                {label}
              </text>
            ))}
            {weeks.map((week, x) =>
              week.map(
                (cell, y) =>
                  cell && (
                    <rect
                      key={cell.date}
                      x={LEFT + x * STEP}
                      y={TOP + y * STEP}
                      width={CELL}
                      height={CELL}
                      rx={2}
                      fill={`var(--heat-${heatLevel(cell.reviews)})`}
                      data-date={cell.date}
                      onMouseEnter={() => setActive(cell)}
                      onClick={() => setActive(cell)}
                    >
                      <title>{`${formatDay(cell.date)}: ${plural(cell.reviews, 'review')}`}</title>
                    </rect>
                  ),
              ),
            )}
          </svg>
        </div>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-600 dark:text-slate-400">
        <p>{active ? `${formatDay(active.date)}: ${plural(active.reviews, 'review')}` : summary}</p>
        <ul aria-label="Reviews per day" className="flex flex-wrap items-center gap-2">
          {heatLevels.map((min, i) => (
            <li key={min} className="flex items-center gap-1 tabular-nums">
              <span className="size-2.5 rounded-xs" style={{ background: `var(--heat-${i})` }} aria-hidden="true" />
              {i === 0 ? '0' : i === heatLevels.length - 1 ? `${min}+` : `${min}–${heatLevels[i + 1] - 1}`}
            </li>
          ))}
        </ul>
      </div>
    </div>
  )
}
