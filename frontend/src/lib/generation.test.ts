import { describe, expect, it } from 'vitest'
import { cardCounts, dismissedJobs, dismissJob, estimateWait, formatDuration } from './generation'

describe('generation helpers', () => {
  it('rounds durations', () => {
    expect([0, 3, 12, 50, 60, 89, 130].map(formatDuration)).toEqual(['5 s', '5 s', '15 s', '50 s', '1 min', '1 min', '2 min'])
  })

  it('estimates the wait as a range', () => {
    expect(estimateWait(20, 5, 10)).toBe('about 2–3 min')
    expect(estimateWait(5, 5, 10)).toBe('about 25–50 s')
    expect(estimateWait(10, 5, 10)).toBe('about 50 s – 2 min')
    expect(estimateWait(1, 1, 2)).toBe('about 5 s')
  })

  it('always names both sources', () => {
    expect(cardCounts(1, 0)).toBe('1 AI card')
    expect(cardCounts(0, 2)).toBe('2 rule-based cards')
    expect(cardCounts(6, 1)).toBe('6 AI cards and 1 rule-based card')
  })

  it('remembers dismissed notices and survives broken storage', () => {
    expect(dismissJob('a')).toEqual(['a'])
    dismissJob('b')
    expect(dismissJob('a')).toEqual(['b', 'a'])
    localStorage.setItem('studyforge.dismissedJobs', '{broken')
    expect(dismissedJobs()).toEqual([])
  })
})
