import { Link } from 'react-router'
import { HealthStatus } from '../components/HealthStatus'
import { Dashboard } from '../components/stats/Dashboard'
import { useAuth } from '../hooks/useAuth'

const features = [
  { title: 'Upload material', text: 'PDF, DOCX, plain text or pasted notes from your lectures.' },
  { title: 'Generate cards', text: 'A local AI model drafts basic, cloze and multiple-choice cards — you approve each one.' },
  { title: 'Review on time', text: 'SM-2 spaced repetition shows every card right before you would forget it.' },
]

export function HomePage() {
  const { user } = useAuth()
  if (user) return <Dashboard name={user.displayName} />

  return (
    <div className="space-y-10">
      <section className="space-y-4">
        <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">Turn lectures into lasting memory</h1>
        <p className="max-w-2xl text-slate-600 dark:text-slate-300">
          StudyForge builds flashcards and practice quizzes from your course material and schedules reviews with spaced
          repetition.
        </p>
        <div className="flex flex-wrap items-center gap-3 pt-2">
          <Link
            to="/register"
            className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white shadow-sm hover:bg-indigo-500 dark:bg-indigo-500 dark:hover:bg-indigo-400"
          >
            Create free account
          </Link>
          <Link
            to="/login"
            className="rounded-lg border border-slate-300 px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800"
          >
            Log in
          </Link>
        </div>
        <HealthStatus />
      </section>

      <section aria-label="Features" className="grid gap-4 sm:grid-cols-3">
        {features.map((f) => (
          <article
            key={f.title}
            className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900"
          >
            <h2 className="font-semibold">{f.title}</h2>
            <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">{f.text}</p>
          </article>
        ))}
      </section>
    </div>
  )
}
