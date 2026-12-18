import type { ReactNode } from 'react'
import { buttonClass } from '../lib/ui'
import { Spinner } from './Spinner'

export function LoadingState({ label }: { label: string }) {
  return (
    <div role="status" className="flex items-center justify-center gap-2 py-16 text-sm text-slate-500 dark:text-slate-400">
      <Spinner /> {label}
    </div>
  )
}

export function ErrorState({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div
      role="alert"
      className="flex flex-col items-center gap-3 rounded-xl border border-red-200 bg-red-50 px-4 py-10 text-center text-sm text-red-700 dark:border-red-500/30 dark:bg-red-500/10 dark:text-red-300"
    >
      <p>{message}</p>
      {onRetry && (
        <button type="button" className={buttonClass('secondary', 'sm')} onClick={onRetry}>
          Try again
        </button>
      )}
    </div>
  )
}

export function EmptyState({ title, text, action }: { title: string; text: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-2 rounded-xl border border-dashed border-slate-300 px-4 py-12 text-center dark:border-slate-700">
      <svg viewBox="0 0 24 24" className="size-8 text-slate-400 dark:text-slate-500" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden="true">
        <rect x="3" y="6" width="14" height="12" rx="2" />
        <path d="M7 3h12a2 2 0 0 1 2 2v10" strokeLinecap="round" />
      </svg>
      <h2 className="font-semibold">{title}</h2>
      <p className="max-w-sm text-sm text-slate-600 dark:text-slate-400">{text}</p>
      {action && <div className="pt-2">{action}</div>}
    </div>
  )
}
