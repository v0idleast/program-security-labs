import { describe, expect, it } from 'vitest'
import { formatJoinCode, validateGroupName, validateJoinCode } from './groups'

describe('groups', () => {
  it('formats codes in two halves', () => {
    expect(formatJoinCode('ABCD2345')).toBe('ABCD-2345')
  })

  it('checks group names', () => {
    expect(validateGroupName('Biology')).toBeUndefined()
    expect(validateGroupName('   ')).toBe('Give the group a name.')
    expect(validateGroupName('x'.repeat(61))).toBe('Use at most 60 characters.')
  })

  it('accepts codes with dashes and spaces', () => {
    expect(validateJoinCode(' abcd-2345 ')).toBeUndefined()
    expect(validateJoinCode('ABCD 2345')).toBeUndefined()
    expect(validateJoinCode(' - ')).toMatch(/Enter the code/)
    expect(validateJoinCode('ABCD')).toMatch(/8 characters/)
  })
})
