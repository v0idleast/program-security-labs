import type { GroupRole } from '../../api/groups'

export function RoleBadge({ role }: { role: GroupRole }) {
  return (
    <span
      className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ${
        role === 'Owner'
          ? 'bg-indigo-100 text-indigo-800 dark:bg-indigo-500/15 dark:text-indigo-300'
          : 'bg-slate-200 text-slate-700 dark:bg-slate-700/60 dark:text-slate-300'
      }`}
    >
      {role}
    </span>
  )
}
