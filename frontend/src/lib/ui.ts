/** Shared Tailwind class sets so buttons and links look the same everywhere. */

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger' | 'dangerGhost'

const base =
  'inline-flex items-center justify-center gap-2 rounded-lg font-semibold transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-500 disabled:cursor-not-allowed disabled:opacity-60'

const variants: Record<ButtonVariant, string> = {
  primary: 'bg-indigo-600 text-white shadow-sm hover:bg-indigo-500 dark:bg-indigo-500 dark:hover:bg-indigo-400',
  secondary:
    'border border-slate-300 bg-white text-slate-700 shadow-sm hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800',
  ghost: 'text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800',
  // A variant of its own: red classes added to `ghost` lose against its grey ones, whatever their order in the class list.
  dangerGhost: 'text-red-700 hover:bg-red-50 dark:text-red-400 dark:hover:bg-red-500/10',
  danger: 'bg-red-600 text-white shadow-sm hover:bg-red-700',
}

export function buttonClass(variant: ButtonVariant = 'primary', size: 'sm' | 'md' = 'md'): string {
  return `${base} ${variants[variant]} ${size === 'sm' ? 'px-2.5 py-1.5 text-xs' : 'px-4 py-2 text-sm'}`
}

export const cardSurface = 'rounded-xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900'

/** Search boxes, selects and dates of filter bars. */
export const filterField =
  'rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden placeholder:text-slate-400 focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-900 dark:placeholder:text-slate-500'

/** Message for a failed request: the server's text for client errors, a generic one otherwise. */
export function errorMessage(error: unknown, fallback: string): string {
  if (error instanceof Error && 'status' in error && typeof error.status === 'number' && error.status < 500) {
    return error.message
  }
  return fallback
}
