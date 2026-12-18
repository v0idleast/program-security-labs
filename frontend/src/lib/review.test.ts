import { describe, expect, it } from 'vitest'
import { describeInterval, formatDuration, formatInterval, gradeButtons, gradeForKey, summarize } from './review'

describe('review helpers', () => {
  it('maps the four buttons to SM-2 grades 1/3/4/5 and keys 1–4', () => {
    expect(gradeButtons.map((b) => [b.label, b.grade, b.key])).toEqual([
      ['Again', 1, '1'],
      ['Hard', 3, '2'],
      ['Good', 4, '3'],
      ['Easy', 5, '4'],
    ])
    expect(gradeForKey('3')).toBe(4)
    expect(gradeForKey('5')).toBeNull()
  })

  it.each([
    [1, '1d', '1 day'],
    [6, '6d', '6 days'],
    [38, '1mo', '1 month'],
    [95, '3mo', '3 months'],
    [400, '1.1y', '1.1 years'],
  ])('formats %i days as %s / %s', (days, short, long) => {
    expect(formatInterval(days)).toBe(short)
    expect(describeInterval(days)).toBe(long)
  })

  it('summarizes a session: lapses, accuracy, skipped cards and time', () => {
    const summary = summarize([
      { cardId: 'a', grade: 4, elapsedMs: 3000 },
      { cardId: 'b', grade: 1, elapsedMs: 5000 },
      { cardId: 'c', grade: 5, elapsedMs: 2000 },
      { cardId: 'd', grade: 3, elapsedMs: 4000 },
      { cardId: 'e', grade: null, elapsedMs: 0 },
    ])

    expect(summary).toEqual({ reviewed: 4, skipped: 1, again: 1, accuracy: 75, totalMs: 14000, byGrade: { 1: 1, 3: 1, 4: 1, 5: 1 } })
    expect(summarize([]).accuracy).toBe(0)
  })

  it('formats durations', () => {
    expect(formatDuration(42_000)).toBe('42 s')
    expect(formatDuration(65_000)).toBe('1 min 05 s')
  })
})
