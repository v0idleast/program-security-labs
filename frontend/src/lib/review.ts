import type { GradePreview, SchedulerKind } from '../api/reviews'

export type GradeTone = 'red' | 'amber' | 'emerald' | 'sky'

/** The four grade buttons and the SM-2 grade (0–5) each one sends. Keys 1–4 press them. */
export const gradeButtons = [
  { grade: 1, label: 'Again', key: '1', tone: 'red', hint: 'Forgot it' },
  { grade: 3, label: 'Hard', key: '2', tone: 'amber', hint: 'Recalled with effort' },
  { grade: 4, label: 'Good', key: '3', tone: 'emerald', hint: 'Recalled after a moment' },
  { grade: 5, label: 'Easy', key: '4', tone: 'sky', hint: 'Instant recall' },
] as const satisfies readonly { grade: number; label: string; key: string; tone: GradeTone; hint: string }[]

export const schedulerLabels: Record<SchedulerKind, string> = { Sm2: 'SM-2', Leitner: 'Leitner boxes' }

/** Grades below 3 mean the card was forgotten (SM-2 "lapse"). */
export function isLapse(grade: number): boolean {
  return grade < 3
}

/** Compact interval for a grade button: 1d, 6d, 3mo, 1.5y. */
export function formatInterval(days: number): string {
  if (days < 1) return 'now'
  if (days < 30) return `${days}d`
  if (days < 365) return `${Math.round(days / 30)}mo`
  const years = Math.round((days / 365) * 10) / 10
  return `${years}y`
}

/** Spoken form of an interval for screen readers: "1 day", "6 days", "3 months". */
export function describeInterval(days: number): string {
  if (days < 30) return `${days} ${days === 1 ? 'day' : 'days'}`
  if (days < 365) {
    const months = Math.round(days / 30)
    return `${months} ${months === 1 ? 'month' : 'months'}`
  }
  const years = Math.round((days / 365) * 10) / 10
  return `${years} ${years === 1 ? 'year' : 'years'}`
}

export function intervalFor(grades: GradePreview[], grade: number): number | null {
  return grades.find((g) => g.grade === grade)?.intervalDays ?? null
}

/** Grade button for a keyboard key (1–4), if any. */
export function gradeForKey(key: string): number | null {
  return gradeButtons.find((b) => b.key === key)?.grade ?? null
}

export interface SessionResult {
  cardId: string
  /** Grade given, or null when the card was skipped (already reviewed elsewhere). */
  grade: number | null
  elapsedMs: number
}

export interface SessionSummary {
  reviewed: number
  skipped: number
  again: number
  /** Share of reviewed cards that were remembered (grade ≥ 3), 0–100. */
  accuracy: number
  totalMs: number
  byGrade: Record<number, number>
}

export function summarize(results: SessionResult[]): SessionSummary {
  const graded = results.filter((r): r is SessionResult & { grade: number } => r.grade !== null)
  const byGrade: Record<number, number> = {}
  for (const r of graded) byGrade[r.grade] = (byGrade[r.grade] ?? 0) + 1
  const remembered = graded.filter((r) => !isLapse(r.grade)).length
  return {
    reviewed: graded.length,
    skipped: results.length - graded.length,
    again: graded.length - remembered,
    accuracy: graded.length === 0 ? 0 : Math.round((remembered / graded.length) * 100),
    totalMs: graded.reduce((sum, r) => sum + r.elapsedMs, 0),
    byGrade,
  }
}

/** "1 min 05 s", "42 s". */
export function formatDuration(ms: number): string {
  const seconds = Math.round(ms / 1000)
  if (seconds < 60) return `${seconds} s`
  const minutes = Math.floor(seconds / 60)
  return `${minutes} min ${String(seconds % 60).padStart(2, '0')} s`
}
