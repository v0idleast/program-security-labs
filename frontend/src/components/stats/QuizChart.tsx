import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { QuizAttempt } from '../../api/stats'
import { formatDateTime } from '../../lib/quiz'
import { axisProps, chartMargin, tooltipProps } from './chartStyle'

/** Result of every completed quiz, in order. */
export function QuizChart({ attempts }: { attempts: QuizAttempt[] }) {
  const data = attempts.map((a, i) => ({ n: i + 1, percent: a.percent, title: `${a.deckTitle ?? 'Deleted deck'} · ${formatDateTime(a.finishedAt)}` }))
  return (
    <div className="h-48" role="img" aria-label="Line chart of quiz results. The same numbers are in the list below.">
      <ResponsiveContainer width="100%" height="100%">
        <LineChart data={data} margin={chartMargin} accessibilityLayer={false}>
          <CartesianGrid vertical={false} stroke="var(--chart-grid)" />
          <XAxis dataKey="n" padding={{ left: 12, right: 12 }} {...axisProps} minTickGap={16} tickFormatter={(n: number) => `#${n}`} />
          <YAxis {...axisProps} axisLine={false} domain={[0, 100]} ticks={[0, 25, 50, 75, 100]} tickFormatter={(v: number) => `${v}%`} width={64} />
          <Tooltip {...tooltipProps} formatter={(v) => `${String(v)}%`} labelFormatter={(n) => data[Number(n) - 1]?.title ?? ''} />
          <Line
            dataKey="percent"
            name="Result"
            stroke="var(--chart-1)"
            strokeWidth={2}
            dot={{ r: 4, fill: 'var(--chart-1)', stroke: 'var(--chart-surface)', strokeWidth: 2 }}
            activeDot={{ r: 6 }}
            isAnimationActive={false}
          />
        </LineChart>
      </ResponsiveContainer>
    </div>
  )
}
