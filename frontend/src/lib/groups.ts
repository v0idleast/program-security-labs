import { groupLimits } from '../api/groups'

/** Eight characters are easier to read and dictate in two halves: `ABCD-2345`. */
export function formatJoinCode(code: string): string {
  return `${code.slice(0, 4)}-${code.slice(4)}`
}

export function validateGroupName(name: string): string | undefined {
  const value = name.trim()
  if (!value) return 'Give the group a name.'
  if (value.length > groupLimits.name) return `Use at most ${groupLimits.name} characters.`
  return undefined
}

export function validateJoinCode(code: string): string | undefined {
  const length = code.replace(/[\s-]/g, '').length
  if (length === 0) return 'Enter the code you got from the group owner.'
  return length === 8 ? undefined : 'A code has 8 characters, like ABCD-2345.'
}
