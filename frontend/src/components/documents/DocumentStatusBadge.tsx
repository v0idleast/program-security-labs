import type { DocumentStatus } from '../../api/documents'
import { statusInfo, type StatusTone } from '../../lib/documents'
import { Spinner } from '../Spinner'

const toneStyles: Record<StatusTone, string> = {
  neutral: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300',
  progress: 'bg-sky-100 text-sky-800 dark:bg-sky-500/15 dark:text-sky-300',
  success: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300',
  error: 'bg-red-100 text-red-700 dark:bg-red-500/15 dark:text-red-300',
}

/** Processing state of a document; announced politely to screen readers when it changes. */
export function DocumentStatusBadge({ status }: { status: DocumentStatus }) {
  const { label, tone } = statusInfo[status]
  return (
    <span aria-live="polite" className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-2 py-0.5 text-xs font-medium ${toneStyles[tone]}`}>
      {tone === 'progress' && <Spinner className="size-3" />}
      {label}
    </span>
  )
}
