/** Shared look of the Recharts charts; the colours are CSS variables that follow the theme. */
export const axisProps = {
  tick: { fill: 'var(--chart-ink)', fontSize: 12 },
  stroke: 'var(--chart-axis)',
  tickLine: false,
} as const

export const tooltipProps = {
  contentStyle: { background: 'var(--chart-surface)', border: '1px solid var(--chart-axis)', borderRadius: 8, fontSize: 13 },
  labelStyle: { color: 'var(--chart-ink)' },
  itemStyle: { color: 'var(--chart-text)' },
  isAnimationActive: false,
} as const

export const chartMargin = { top: 8, right: 8, bottom: 0, left: -16 }
