/** Where to go after signing in: the page the user was sent away from, if it is a local path. */
export function redirectTarget(state: unknown, fallback = '/'): string {
  const from = (state as { from?: unknown } | null)?.from
  return typeof from === 'string' && from.startsWith('/') && !from.startsWith('//') ? from : fallback
}
