import { describe, expect, it } from 'vitest'
import { activityBars, formatPercent, formatStudyTime, heatLevel, heatmapWeeks, parseDay, periodFrom } from './stats'

const day = (date: string, reviews = 0, remembered = 0) => ({ date, reviews, remembered })

describe('statistics helpers', () => {
  it('never shows an unknown percentage as zero', () => {
    expect(formatPercent(null)).toBe('–')
    expect(formatPercent(0)).toBe('0%')
  })

  it.each([
    [0, '0 s'],
    [59_400, '59 s'],
    [60_000, '1 min'],
    [3_599_000, '1 h 00 min'],
    [11_100_000, '3 h 05 min'],
  ])('formats %i ms as %s', (ms, text) => expect(formatStudyTime(ms)).toBe(text))

  it('accepts only offered periods', () => {
    expect(periodFrom('90')).toBe(90)
    expect(periodFrom('91')).toBe(30)
    expect(periodFrom(null)).toBe(30)
  })

  it('reads a calendar day as local, whatever the time zone', () => {
    const date = parseDay('2026-03-01')
    expect([date.getFullYear(), date.getMonth(), date.getDate(), date.getHours()]).toEqual([2026, 2, 1, 0])
  })

  it('draws one bar per day for short periods', () => {
    expect(activityBars([day('2026-12-07', 3, 2), day('2026-12-08')])).toEqual([
      { label: '7 Dec', remembered: 2, forgotten: 1 },
      { label: '8 Dec', remembered: 0, forgotten: 0 },
    ])
  })

  it('groups long periods into weeks ending today without losing reviews', () => {
    const days = Array.from({ length: 36 }, (_, i) => day(`2026-10-${String(i + 1).padStart(2, '0')}`, 2, 1))
    const bars = activityBars(days)
    expect(bars).toHaveLength(6)
    expect(bars[0]).toEqual({ label: '1 Oct', remembered: 1, forgotten: 1 })
    expect(bars[5]).toMatchObject({ remembered: 7, forgotten: 7 })
    expect(bars.reduce((n, b) => n + b.remembered + b.forgotten, 0)).toBe(72)
  })

  it.each([
    [0, 0],
    [1, 1],
    [4, 1],
    [5, 2],
    [19, 3],
    [20, 4],
    [500, 4],
  ])('%i reviews have shade %i', (reviews, level) => expect(heatLevel(reviews)).toBe(level))

  it('lays the heatmap out in weeks from Monday to Sunday', () => {
    // 2026-10-21 is a Wednesday, 2026-10-27 a Tuesday; the clocks change in between.
    const weeks = heatmapWeeks({ from: '2026-10-21', to: '2026-10-27', days: [day('2026-10-25', 4, 4)] })
    expect(weeks.map((w) => w.map((c) => c?.date.slice(-2) ?? null))).toEqual([
      [null, null, '21', '22', '23', '24', '25'],
      ['26', '27', null, null, null, null, null],
    ])
    expect(weeks[0][6]?.reviews).toBe(4)
  })
})
