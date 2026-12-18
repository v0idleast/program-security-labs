import type { ReactNode } from 'react'
import { cardSurface } from '../../lib/ui'

/** One headline number; place tiles inside a `<dl>`. */
export function StatTile({ label, value, note }: { label: string; value: ReactNode; note?: ReactNode }) {
  return (
    <div className={`${cardSurface} px-4 py-3`}>
      <dt className="text-sm text-slate-600 dark:text-slate-400">{label}</dt>
      <dd className="mt-1 text-2xl font-semibold tracking-tight">{value}</dd>
      {note && <dd className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">{note}</dd>}
    </div>
  )
}
