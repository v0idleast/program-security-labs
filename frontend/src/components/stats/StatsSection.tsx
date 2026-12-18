import { useId, type ReactNode } from 'react'
import { cardSurface } from '../../lib/ui'

/** Titled panel of the statistics pages. */
export function StatsSection({ title, hint, children }: { title: string; hint?: string; children: ReactNode }) {
  const id = useId()
  return (
    <section aria-labelledby={id} className={`${cardSurface} min-w-0 space-y-4 p-4 sm:p-5`}>
      <div>
        <h2 id={id} className="font-semibold">
          {title}
        </h2>
        {hint && <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">{hint}</p>}
      </div>
      {children}
    </section>
  )
}

export function NothingYet({ children }: { children: ReactNode }) {
  return <p className="py-4 text-sm text-slate-600 dark:text-slate-400">{children}</p>
}
