import type { GenerationJob } from '../api/generation'

export function isActive(job: GenerationJob): boolean {
  return job.status === 'Queued' || job.status === 'Running'
}

/** "45 s", "2 min": deliberately rough, because generation speed varies. */
export function formatDuration(seconds: number): string {
  if (seconds < 55) return `${Math.max(5, Math.ceil(seconds / 5) * 5)} s`
  return `${Math.round(seconds / 60)} min`
}

/** Expected wait for an AI generation; the range covers English (fast) to Ukrainian (slow) text. */
export function estimateWait(count: number, secondsFast: number, secondsSlow: number): string {
  const [fast, slow] = [formatDuration(count * secondsFast), formatDuration(count * secondsSlow)]
  if (fast === slow) return `about ${fast}`
  const [fastValue, fastUnit] = fast.split(' ')
  return slow.endsWith(fastUnit) ? `about ${fastValue}–${slow}` : `about ${fast} – ${slow}`
}

export function countLabel(count: number, kind: string): string {
  return `${count} ${kind} ${count === 1 ? 'card' : 'cards'}`
}

/** "8 AI cards", "6 AI cards and 2 rule-based cards": both sources are always named. */
export function cardCounts(aiCards: number, ruleCards: number): string {
  if (ruleCards === 0) return countLabel(aiCards, 'AI')
  if (aiCards === 0) return countLabel(ruleCards, 'rule-based')
  return `${countLabel(aiCards, 'AI')} and ${countLabel(ruleCards, 'rule-based')}`
}

const dismissedKey = 'studyforge.dismissedJobs'

export function dismissedJobs(): string[] {
  try {
    const value: unknown = JSON.parse(localStorage.getItem(dismissedKey) ?? '[]')
    return Array.isArray(value) ? value.filter((v) => typeof v === 'string') : []
  } catch {
    return []
  }
}

/** Remembers that the student closed the result notice of a job. */
export function dismissJob(id: string): string[] {
  const next = [...dismissedJobs().filter((d) => d !== id), id].slice(-50)
  localStorage.setItem(dismissedKey, JSON.stringify(next))
  return next
}
