import type { DayActivity, Heatmap } from '../api/stats'

/** Periods offered on the statistics page. */
export const periods = [
  { days: 7, label: 'Last 7 days' },
  { days: 30, label: 'Last 30 days' },
  { days: 90, label: 'Last 90 days' },
  { days: 180, label: 'Last 6 months' },
  { days: 365, label: 'Last year' },
] as const

export const DEFAULT_DAYS = 30

export function periodFrom(value: string | null): number {
  return periods.find((p) => String(p.days) === value)?.days ?? DEFAULT_DAYS
}

export function formatPercent(value: number | null): string {
  return value === null ? '–' : `${value}%`
}

export function plural(count: number, one: string, many = `${one}s`): string {
  return `${count.toLocaleString('en')} ${count === 1 ? one : many}`
}

/** "45 s", "12 min", "3 h 05 min". */
export function formatStudyTime(ms: number): string {
  const seconds = Math.round(ms / 1000)
  if (seconds < 60) return `${seconds} s`
  const minutes = Math.round(seconds / 60)
  if (minutes < 60) return `${minutes} min`
  return `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')} min`
}

/** Local date of a `YYYY-MM-DD` calendar day (`new Date(text)` would read it as UTC and may shift it). */
export function parseDay(day: string): Date {
  const [year, month, date] = day.split('-').map(Number)
  return new Date(year, month - 1, date)
}

export function formatDay(day: string): string {
  return parseDay(day).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' })
}

export type ActivityBar = { label: string } & Record<'remembered' | 'forgotten', number>

export function activityBars(days: DayActivity[]): ActivityBar[] {
  return dayBars(days, (d) => ({ remembered: d.remembered, forgotten: d.reviews - d.remembered }))
}

/** One bar per day up to 31 days, else one per week; weeks end today, so only the first may be shorter. */
export function dayBars<T extends { date: string }, K extends string>(days: T[], values: (day: T) => Record<K, number>): ({ label: string } & Record<K, number>)[] {
  const size = days.length > 31 ? 7 : 1
  const bars: ({ label: string } & Record<K, number>)[] = []
  for (let end = days.length; end > 0; end -= size) {
    const group = days.slice(Math.max(0, end - size), end)
    const total = group.map(values).reduce((sum, v) => {
      const next = { ...sum }
      for (const key of Object.keys(v) as K[]) next[key] += v[key]
      return next
    })
    const first = formatDay(group[0].date)
    bars.unshift({ ...total, label: group.length === 1 ? first : `${first} – ${formatDay(group[group.length - 1].date)}` })
  }
  return bars
}

/** Lowest number of reviews of each heatmap shade (shade 0 = none). */
export const heatLevels = [0, 1, 5, 10, 20] as const

export function heatLevel(reviews: number): number {
  return heatLevels.findLastIndex((min) => reviews >= min)
}

export interface HeatCell {
  date: string
  reviews: number
}

/** Columns of Monday-to-Sunday weeks; null = outside the period. */
export function heatmapWeeks(heatmap: Heatmap): (HeatCell | null)[][] {
  const counts = new Map(heatmap.days.map((d) => [d.date, d.reviews]))
  const first = parseDay(heatmap.from)
  const cells: (HeatCell | null)[] = Array.from({ length: (first.getDay() + 6) % 7 }, () => null)
  for (let i = 0; ; i++) {
    const d = new Date(first.getFullYear(), first.getMonth(), first.getDate() + i)
    const date = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
    if (date > heatmap.to) break
    cells.push({ date, reviews: counts.get(date) ?? 0 })
  }
  while (cells.length % 7 !== 0) cells.push(null)
  return Array.from({ length: cells.length / 7 }, (_, week) => cells.slice(week * 7, week * 7 + 7))
}
