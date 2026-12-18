/** Client-side checks mirroring the API rules, so most mistakes are caught before a request. */

export type FieldErrors<T extends string> = Partial<Record<T, string>>

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

export function validateEmail(email: string): string | undefined {
  const value = email.trim()
  if (!value) return 'Enter your email address.'
  if (value.length > 254 || !EMAIL_PATTERN.test(value)) return 'Enter a valid email address.'
  return undefined
}

export function validateNewPassword(password: string): string | undefined {
  if (password.length < 8) return 'Use at least 8 characters.'
  if (password.length > 128) return 'Use at most 128 characters.'
  if (!/\p{L}/u.test(password) || !/\d/.test(password)) return 'Include at least one letter and one digit.'
  return undefined
}

export function validateDisplayName(name: string): string | undefined {
  const value = name.trim()
  if (value.length < 2) return 'Enter at least 2 characters.'
  if (value.length > 50) return 'Use at most 50 characters.'
  return undefined
}

/** Drops fields without an error, so an empty object means "valid". */
export function compactErrors<T extends string>(errors: FieldErrors<T>): FieldErrors<T> {
  return Object.fromEntries(Object.entries(errors).filter(([, message]) => message)) as FieldErrors<T>
}
