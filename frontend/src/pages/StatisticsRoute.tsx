import { lazy, Suspense } from 'react'
import { LoadingState } from '../components/StatePanels'

// The charting library is large, so it is loaded only with this page.
const StatisticsPage = lazy(() => import('./StatisticsPage').then((m) => ({ default: m.StatisticsPage })))

export function StatisticsRoute() {
  return (
    <Suspense fallback={<LoadingState label="Loading statistics…" />}>
      <StatisticsPage />
    </Suspense>
  )
}
