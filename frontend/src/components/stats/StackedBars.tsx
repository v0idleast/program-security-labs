import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { axisProps, chartMargin, tooltipProps } from './chartStyle'
import { ChartNumbers, DataTable } from './DataTable'

interface StackedBarsProps<K extends string> {
  /** What is counted, e.g. "reviews over time". */
  title: string
  bars: ({ label: string } & Record<K, number>)[]
  /** Two series, bottom first. */
  series: readonly { key: K; label: string; color: string }[]
  totalLabel: string
}

/** Two stacked series over time, with legend and the numbers as a table. */
export function StackedBars<K extends string>({ title, bars, series, totalLabel }: StackedBarsProps<K>) {
  const totalOf = (bar: Record<K, number>) => series.reduce((sum, s) => sum + bar[s.key], 0)
  return (
    <div className="space-y-3">
      <ul aria-label="Legend" className="flex gap-4 text-xs text-slate-600 dark:text-slate-400">
        {series.map((s) => (
          <li key={s.key} className="flex items-center gap-1.5">
            <span className="size-2.5 rounded-sm" style={{ background: s.color }} aria-hidden="true" />
            {s.label}
          </li>
        ))}
      </ul>
      <div className="h-56" role="img" aria-label={`Bar chart of ${title}. The same numbers are in the table below.`}>
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={bars} margin={chartMargin} accessibilityLayer={false}>
            <CartesianGrid vertical={false} stroke="var(--chart-grid)" />
            <XAxis dataKey="label" {...axisProps} minTickGap={24} tickFormatter={(label: string) => label.split(' – ')[0]} />
            <YAxis {...axisProps} axisLine={false} allowDecimals={false} />
            <Tooltip {...tooltipProps} cursor={{ fill: 'var(--chart-grid)', opacity: 0.6 }} />
            {series.map((s, i) => (
              <Bar
                key={s.key}
                dataKey={s.key as string}
                name={s.label}
                stackId="bars"
                fill={s.color}
                stroke="var(--chart-surface)"
                strokeWidth={1}
                maxBarSize={24}
                radius={i === series.length - 1 ? [4, 4, 0, 0] : 0}
                isAnimationActive={false}
              />
            ))}
          </BarChart>
        </ResponsiveContainer>
      </div>
      <ChartNumbers>
        <DataTable
          caption={title.charAt(0).toUpperCase() + title.slice(1)}
          head={['Date', ...series.map((s) => s.label), totalLabel]}
          rows={bars.filter((b) => totalOf(b) > 0).map((b) => ({ key: b.label, cells: [b.label, ...series.map((s) => b[s.key]), totalOf(b)] }))}
        />
      </ChartNumbers>
    </div>
  )
}
