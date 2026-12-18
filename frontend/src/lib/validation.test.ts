import { describe, expect, it } from 'vitest'
import { compactErrors, validateDisplayName, validateEmail, validateNewPassword } from './validation'
import { redirectTarget } from './redirect'

describe('validation', () => {
  it.each([
    ['', 'Enter your email address.'],
    ['ann', 'Enter a valid email address.'],
    ['ann@uni', 'Enter a valid email address.'],
    [' ann@uni.test ', undefined],
  ])('validateEmail(%j)', (input, expected) => {
    expect(validateEmail(input)).toBe(expected)
  })

  it.each([
    ['short1', 'Use at least 8 characters.'],
    ['onlyletters', 'Include at least one letter and one digit.'],
    ['12345678', 'Include at least one letter and one digit.'],
    ['пароль123', undefined],
    ['correct-horse-7', undefined],
    ['a1'.repeat(65), 'Use at most 128 characters.'],
  ])('validateNewPassword(%j)', (input, expected) => {
    expect(validateNewPassword(input)).toBe(expected)
  })

  it('validates display name length after trimming', () => {
    expect(validateDisplayName(' A ')).toBe('Enter at least 2 characters.')
    expect(validateDisplayName('x'.repeat(51))).toBe('Use at most 50 characters.')
    expect(validateDisplayName('Ann')).toBeUndefined()
  })

  it('compactErrors drops empty entries', () => {
    expect(compactErrors({ email: undefined, password: 'bad' })).toEqual({ password: 'bad' })
  })
})

describe('redirectTarget', () => {
  it('accepts local paths only', () => {
    expect(redirectTarget({ from: '/account' })).toBe('/account')
    expect(redirectTarget({ from: '//evil.example' })).toBe('/')
    expect(redirectTarget({ from: 'https://evil.example' })).toBe('/')
    expect(redirectTarget(null)).toBe('/')
  })
})
