import { useHealthQuery } from '../api/health'

export function HealthStatus() {
  const { data, isPending, isError } = useHealthQuery()

  let dot = 'bg-slate-400'
  let text = 'Checking backend…'
  if (isError) {
    dot = 'bg-red-500'
    text = 'Backend unreachable — is the API running on port 5080?'
  } else if (data) {
    dot = data.status === 'Healthy' ? 'bg-emerald-500' : 'bg-amber-500'
    text = `Backend ${data.status.toLowerCase()} · v${data.version}`
  }

  return (
    <div role="status" aria-busy={isPending} className="flex items-center gap-2 text-sm text-slate-600 dark:text-slate-300">
      <span className={`size-2.5 shrink-0 rounded-full ${dot}`} aria-hidden="true" />
      <span>{text}</span>
    </div>
  )
}
