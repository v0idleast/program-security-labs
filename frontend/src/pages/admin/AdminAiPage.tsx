import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { adminKeys, fetchAdminAi, fetchUsage, type AdminAi, type Usage } from '../../api/admin'
import { Pill } from '../../components/admin/Pill'
import { ErrorState, LoadingState } from '../../components/StatePanels'
import { DataTable } from '../../components/stats/DataTable'
import { StackedBars } from '../../components/stats/StackedBars'
import { NothingYet, StatsSection } from '../../components/stats/StatsSection'
import { StatTile } from '../../components/stats/StatTile'
import { useFilters } from '../../hooks/useFilters'
import { formatBytes } from '../../lib/documents'
import { dayBars, formatStudyTime, periodFrom, periods, plural } from '../../lib/stats'
import { buttonClass, filterField } from '../../lib/ui'

const providerNames = { Ollama: 'Ollama, on this computer', RuleBased: 'Rule-based, no AI', Claude: 'Claude, paid online service' } as const

const series = [
  { key: 'ai', label: 'AI cards', color: 'var(--chart-1)' },
  { key: 'rules', label: 'Rule-based cards', color: 'var(--chart-2)' },
] as const

/** AI provider and usage (`/admin/ai?days=`). */
export function AdminAiPage() {
  const { get, set } = useFilters()
  const days = periodFrom(get('days'))
  const ai = useQuery({ queryKey: adminKeys.ai, queryFn: ({ signal }) => fetchAdminAi(signal) })
  const usage = useQuery({ queryKey: adminKeys.usage(days), queryFn: ({ signal }) => fetchUsage(days, signal), placeholderData: keepPreviousData })

  return (
    <div className="space-y-6">
      {ai.isPending && <LoadingState label="Checking the AI provider…" />}
      {ai.isError && <ErrorState message="Could not check the AI provider." onRetry={() => ai.refetch()} />}
      {ai.data && <Provider ai={ai.data} checking={ai.isFetching} onCheck={() => ai.refetch()} />}

      <label className="flex items-center gap-2 text-sm">
        Usage in
        <select value={days} onChange={(e) => set('days', e.target.value)} className={filterField}>
          {periods.map((p) => (
            <option key={p.days} value={p.days}>
              {p.label}
            </option>
          ))}
        </select>
      </label>
      {usage.isPending && <LoadingState label="Loading usage…" />}
      {usage.isError && <ErrorState message="Could not load the usage." onRetry={() => usage.refetch()} />}
      {usage.data && <UsageReport usage={usage.data} />}
    </div>
  )
}

function Provider({ ai, checking, onCheck }: { ai: AdminAi; checking: boolean; onCheck: () => void }) {
  return (
    <StatsSection title="AI provider" hint="Provider and models are set in the server's configuration. Students choose among the installed models.">
      <div className="flex flex-wrap items-center gap-2 text-sm">
        <span className="font-medium">{providerNames[ai.provider]}</span>
        <Pill tone={ai.isAvailable ? 'good' : 'bad'}>{ai.isAvailable ? 'Available' : 'Not available'}</Pill>
        <Pill tone={ai.isPaid ? 'bad' : 'neutral'}>{ai.isPaid ? 'Costs money' : 'Free'}</Pill>
        <button type="button" className={`${buttonClass('secondary', 'sm')} ml-auto`} disabled={checking} onClick={onCheck}>
          {checking ? 'Checking…' : 'Check again'}
        </button>
      </div>
      {!ai.isAvailable && (
        <p role="status" className="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2.5 text-sm text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
          {ai.reason} Students can still generate rule-based cards.
        </p>
      )}
      {ai.models.length > 0 && (
        <ul aria-label="Models" className="divide-y divide-slate-100 dark:divide-slate-800">
          {ai.models.map((model) => (
            <li key={model.name} className="flex flex-wrap items-center gap-x-3 gap-y-1 py-2 text-sm">
              <span className="font-medium">{model.label}</span>
              <code className="text-xs text-slate-600 dark:text-slate-400">{model.name}</code>
              {model.isDefault && <Pill tone="admin">Default</Pill>}
              <Pill tone={model.isInstalled ? 'good' : 'neutral'}>{model.isInstalled ? 'Installed' : ai.isAvailable ? 'Not installed' : 'Not found'}</Pill>
              <span className="text-xs text-slate-600 sm:ml-auto dark:text-slate-400">{[model.build, model.sizeBytes && formatBytes(model.sizeBytes)].filter(Boolean).join(' · ')}</span>
            </li>
          ))}
        </ul>
      )}
      <dl className="grid grid-cols-2 gap-x-4 gap-y-2 text-sm sm:grid-cols-4">
        {[
          ['Default daily limit', plural(ai.defaultDailyQuota, 'AI card')],
          ['Cards per generation', `at most ${ai.maxCardsPerJob}`],
          ['Time limit per request', `${ai.requestTimeoutSeconds} s`],
          ['Jobs now', plural(ai.activeJobs, 'job')],
        ].map(([label, value]) => (
          <div key={label}>
            <dt className="text-xs text-slate-500 dark:text-slate-400">{label}</dt>
            <dd className="font-medium">{value}</dd>
          </div>
        ))}
      </dl>
    </StatsSection>
  )
}

function UsageReport({ usage }: { usage: Usage }) {
  const { totals } = usage
  return (
    <>
      <dl className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <StatTile label="AI cards" value={usage.aiCards.toLocaleString('en')} note={`in ${plural(usage.jobs, 'generation')}`} />
        <StatTile label="Rule-based cards" value={usage.ruleCards.toLocaleString('en')} note={`${plural(usage.fallbackJobs, 'generation')} had to do without AI`} />
        <StatTile label="Generating time" value={formatStudyTime(usage.seconds * 1000)} note={`${plural(usage.failedJobs, 'generation')} failed`} />
        <StatTile label="Tokens" value={(usage.inputTokens + usage.outputTokens).toLocaleString('en')} note={`${usage.inputTokens.toLocaleString('en')} read, ${usage.outputTokens.toLocaleString('en')} written`} />
      </dl>
      <StatsSection title="Generated cards" hint="All accounts together; days in UTC.">
        {usage.aiCards + usage.ruleCards > 0 ? (
          <StackedBars title="generated cards over time" bars={dayBars(usage.daily, (d) => ({ ai: d.aiCards, rules: d.ruleCards }))} series={series} totalLabel="Cards" />
        ) : (
          <NothingYet>No cards were generated in this period.</NothingYet>
        )}
        {usage.models.length > 0 && (
          <DataTable caption="Use per model" head={['Model', 'Generations', 'AI cards']} rows={usage.models.map((m) => ({ key: m.model, cells: [m.model, m.jobs, m.aiCards] }))} />
        )}
      </StatsSection>
      <StatsSection title="System" hint="Now, all accounts together.">
        <dl className="grid grid-cols-2 gap-x-4 gap-y-3 text-sm sm:grid-cols-4">
          {(
            [
              ['Accounts', totals.users],
              ['Blocked accounts', totals.blockedUsers],
              ['Groups', totals.groups],
              ['Decks', totals.decks],
              ['Cards', totals.cards],
              ['Materials', totals.documents],
              ['Reviews', totals.reviews],
            ] as const
          ).map(([label, value]) => (
            <div key={label}>
              <dt className="text-xs text-slate-500 dark:text-slate-400">{label}</dt>
              <dd className="text-lg font-semibold tabular-nums">{value.toLocaleString('en')}</dd>
            </div>
          ))}
        </dl>
      </StatsSection>
    </>
  )
}
