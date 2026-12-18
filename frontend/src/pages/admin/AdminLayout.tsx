import { NavLink, Outlet } from 'react-router'
import { Pill } from '../../components/admin/Pill'

const tabs = [
  { to: '/admin/users', label: 'Accounts' },
  { to: '/admin/ai', label: 'AI and usage' },
  { to: '/admin/audit', label: 'Audit log' },
]

/** Frame of the administration pages, visibly apart from the student's own pages. */
export function AdminLayout() {
  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-indigo-200 bg-indigo-50/60 px-4 py-4 dark:border-indigo-500/30 dark:bg-indigo-500/5">
        <div className="flex flex-wrap items-center gap-2">
          <h1 className="text-2xl font-bold tracking-tight">Administration</h1>
          <Pill tone="admin">Administrators only</Pill>
        </div>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">Accounts, AI limits and the audit log. Decks, cards and materials of students stay private.</p>
      </div>
      <nav aria-label="Administration" className="flex gap-1 overflow-x-auto overflow-y-hidden border-b border-slate-200 dark:border-slate-800">
        {tabs.map((tab) => (
          <NavLink
            key={tab.to}
            to={tab.to}
            className={({ isActive }) =>
              `-mb-px shrink-0 border-b-2 px-3 py-2 text-sm font-medium transition ${
                isActive
                  ? 'border-indigo-600 text-indigo-700 dark:border-indigo-400 dark:text-indigo-300'
                  : 'border-transparent text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-slate-100'
              }`
            }
          >
            {tab.label}
          </NavLink>
        ))}
      </nav>
      <Outlet />
    </div>
  )
}
