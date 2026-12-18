import type { ReactNode } from 'react'

const highlights = [
  'Flashcards drafted from your own lecture notes',
  'Reviews scheduled right before you would forget',
  'Practice quizzes with instant feedback',
]

interface AuthShellProps {
  title: string
  subtitle: string
  children: ReactNode
  footer: ReactNode
}

/** Two-column frame for the sign-in and sign-up pages; the side panel is hidden on small screens. */
export function AuthShell({ title, subtitle, children, footer }: AuthShellProps) {
  return (
    <div className="mx-auto grid w-full max-w-4xl overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm sm:my-4 lg:grid-cols-2 dark:border-slate-800 dark:bg-slate-900">
      <aside className="relative hidden flex-col justify-between overflow-hidden bg-gradient-to-br from-indigo-600 via-indigo-500 to-violet-500 p-10 text-white lg:flex">
        <div aria-hidden="true" className="absolute -top-24 -right-24 size-72 rounded-full bg-white/10 blur-2xl" />
        <div aria-hidden="true" className="absolute -bottom-32 -left-16 size-80 rounded-full bg-violet-300/20 blur-3xl" />
        <div className="relative space-y-3">
          <p className="text-sm font-medium tracking-wide text-indigo-100 uppercase">StudyForge</p>
          <p className="text-2xl leading-snug font-semibold">Study less often. Remember for longer.</p>
        </div>
        <ul className="relative space-y-3 text-sm text-indigo-50">
          {highlights.map((item) => (
            <li key={item} className="flex items-start gap-3">
              <span className="mt-0.5 inline-flex size-5 shrink-0 items-center justify-center rounded-full bg-white/20">
                <svg viewBox="0 0 24 24" className="size-3.5" fill="none" stroke="currentColor" strokeWidth="3" aria-hidden="true">
                  <path d="m5 12 5 5 9-10" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </span>
              {item}
            </li>
          ))}
        </ul>
      </aside>

      <section className="px-5 py-8 sm:px-10 sm:py-12">
        <div className="mx-auto w-full max-w-sm space-y-6">
          <header className="space-y-1.5">
            <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
            <p className="text-sm text-slate-600 dark:text-slate-400">{subtitle}</p>
          </header>
          {children}
          <p className="text-center text-sm text-slate-600 dark:text-slate-400">{footer}</p>
        </div>
      </section>
    </div>
  )
}
