import { describe, expect, it } from 'vitest'
import type { AuditEntry } from '../api/admin'
import { formatBytes } from './documents'
import { actorName, parseQuota, targetName } from './admin'
import { dayBars } from './stats'

describe('parseQuota', () => {
  it.each([
    ['0', 0],
    ['1000', 1000],
    [' 50 ', 50],
  ])('reads %s', (text, quota) => expect(parseQuota(text)).toBe(quota))

  it.each(['', ' ', '-1', '1001', '1.5', 'many'])('refuses "%s"', (text) => expect(parseQuota(text)).toBe('Enter a whole number from 0 to 1,000.'))
})

describe('audit names', () => {
  const entry: AuditEntry = {
    id: 'e', timestamp: '2026-12-08T10:00:00Z', actor: null, action: 'DeleteDeck', outcome: 'Success', targetType: 'Deck', targetId: '12345678-aaaa', targetUser: null, details: null,
  }

  it('shows accounts by name and everything else only by kind and id', () => {
    expect(targetName(entry)).toBe('Deck 12345678')
    expect(targetName({ ...entry, targetUser: { id: 'u', displayName: 'Ann', email: 'ann@uni.test' } })).toBe('Ann (ann@uni.test)')
    expect(targetName({ ...entry, targetUser: { id: 'abcdefgh-1', displayName: null, email: null } })).toBe('Deleted account abcdefgh')
  })

  it('tells the server from somebody who was not signed in', () => {
    expect(actorName(entry)).toBe('Server')
    expect(actorName({ ...entry, action: 'SignIn', outcome: 'Denied' })).toBe('Not signed in')
  })
})

describe('dayBars', () => {
  it('adds up weeks when there are many days', () => {
    const days = Array.from({ length: 36 }, (_, i) => ({ date: `2026-${i < 30 ? '11' : '12'}-${String((i % 30) + 1).padStart(2, '0')}`, cards: 1 }))
    const bars = dayBars(days, (d) => ({ cards: d.cards }))
    expect(bars.map((b) => b.cards)).toEqual([1, 7, 7, 7, 7, 7])
    expect(bars.at(-1)!.label).toBe('30 Nov – 6 Dec')
  })
})

it('formats gigabytes', () => expect(formatBytes(5_225_388_164)).toBe('4.9 GB'))
