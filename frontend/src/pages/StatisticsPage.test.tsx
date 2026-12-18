import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { statsPath, type StatsOverview, type WeakTopic } from '../api/stats'
import { mockApi, session, type MockReply } from '../test/fetchMock'
import { deckId, quizId, sampleDeck, sampleOverview } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const url = (endpoint: 'overview' | 'heatmap' | 'weak-topics', deck: string | null = null, days?: number) => `GET /api${statsPath(endpoint, deck, days)}`
const heatmap = { body: { from: '2026-06-10', to: '2026-12-08', days: [{ date: '2026-12-08', reviews: 8, remembered: 6 }] } }

function mockStats(overview: StatsOverview, extra: Record<string, MockReply> = {}, topics: WeakTopic[] = []) {
  return mockApi({
    'POST /api/auth/refresh': session(),
    'GET /api/decks': { body: [sampleDeck()] },
    'GET /api/decks?archived=true': { body: [sampleDeck({ id: 'old', title: 'History', isArchived: true })] },
    [url('overview', null, 30)]: { body: overview },
    [url('heatmap')]: heatmap,
    [url('weak-topics', null, 30)]: { body: topics },
    ...extra,
  })
}

const cards = { new: 1, learning: 2, mature: 3, total: 6, suspended: 1, masteryPercent: 50 }
const busy = sampleOverview({
  hasHistory: true,
  due: { today: 5, reviews: 3, newCards: 2, thisWeek: 9 },
  streak: { current: 4, longest: 12, studiedToday: true },
  cards,
  reviews: { total: 8, remembered: 6, accuracyPercent: 75, studyDays: 1, elapsedMs: 90_000, byGrade: {} },
  days: [
    { date: '2026-12-07', reviews: 0, remembered: 0 },
    { date: '2026-12-08', reviews: 8, remembered: 6 },
  ],
  quizzes: { completed: 2, questions: 11, correct: 3, accuracyPercent: 27, bestPercent: 67 },
  quizAttempts: [
    { id: 'first', deckId, deckTitle: 'Cell biology', score: 2, questionCount: 3, percent: 67, finishedAt: '2026-12-07T10:00:00Z' },
    { id: quizId, deckId, deckTitle: 'Cell biology', score: 1, questionCount: 8, percent: 13, finishedAt: '2026-12-08T10:00:00Z' },
  ],
  decks: [{ id: deckId, title: 'Cell biology', isArchived: false, cards, reviews: 8, accuracyPercent: 75, quizzes: 2, quizAccuracyPercent: 27 }],
})

const tile = (label: string) => screen.getByText(label, { selector: 'dt' }).parentElement

describe('StatisticsPage', () => {
  it('shows every figure as readable text', async () => {
    mockStats(busy, {}, [{ kind: 'Section', name: 'Membrane', deckId, deckTitle: 'Cell biology', reviews: 3, accuracyPercent: 33, averageGrade: 2.33 }])
    renderApp('/statistics')

    await screen.findByText('Retention', { selector: 'dt' })
    expect(tile('Due today')).toHaveTextContent('53 to review, 2 new · 9 to review this week')
    expect(tile('Streak')).toHaveTextContent('4 daysLongest: 12 days')
    expect(tile('Retention')).toHaveTextContent('75%6 of 8 reviews remembered')
    expect(tile('Study time')).toHaveTextContent('2 min8 reviews on 1 of 2 days')
    expect(tile('Mastery')).toHaveTextContent('50%3 of 6 cards mature')
    expect(tile('Quiz accuracy')).toHaveTextContent('27%3 of 11 answers right in 2 quizzes')

    expect(within(screen.getByRole('table', { name: 'Reviews over time' })).getAllByRole('row').at(-1)).toHaveTextContent('8 Dec628')
    const quizRows = within(screen.getByRole('table', { name: 'Newest quiz results' })).getAllByRole('row')
    expect(quizRows[1]).toHaveTextContent('1 of 813%')
    expect(within(quizRows[1]).getByRole('link')).toHaveAttribute('href', `/quizzes/${quizId}`)
    expect(within(screen.getByRole('table', { name: 'Statistics per deck' })).getAllByRole('row')[1]).toHaveTextContent('Cell biology650%875%227%')
    expect(within(screen.getByRole('list', { name: 'Cards by learning state' })).getAllByRole('listitem').at(-1)).toHaveTextContent(/Mature.*3$/)
    expect(await screen.findByRole('img', { name: 'Review calendar: 8 reviews on 1 day.' })).toBeInTheDocument()
    expect(within(await screen.findByRole('table', { name: 'Weakest topics' })).getAllByRole('row')[1]).toHaveTextContent('MembraneCell biology32.3')
  })

  it('invites a new student instead of showing empty charts', async () => {
    mockStats(sampleOverview())
    renderApp('/statistics')

    expect(await screen.findByRole('heading', { name: 'No statistics yet' })).toBeInTheDocument()
    expect(screen.queryByText('Retention')).not.toBeInTheDocument()
  })

  it('shows a dash, not 0 %, when a period has no reviews', async () => {
    mockStats(sampleOverview({ hasHistory: true, cards }))
    renderApp('/statistics')

    await screen.findByText('Retention', { selector: 'dt' })
    expect(tile('Retention')).toHaveTextContent('–No reviews in this period')
    expect(screen.getByText('No completed quizzes in this period.')).toBeInTheDocument()
  })

  it('filters by period and deck', async () => {
    const fetchMock = mockStats(busy, {
      [url('overview', null, 90)]: { body: busy },
      [url('overview', deckId, 90)]: { body: busy },
    })
    const user = userEvent.setup()
    renderApp('/statistics')

    await screen.findByRole('option', { name: 'History (archived)' })
    await user.selectOptions(screen.getByLabelText('Period'), '90')
    await user.selectOptions(screen.getByLabelText('Deck'), deckId)

    const requested = () => fetchMock.mock.calls.map(([u]) => `GET ${String(u)}`)
    await waitFor(() => expect(requested()).toContain(url('overview', deckId, 90)))
    expect(requested()).toContain(url('weak-topics', deckId, 90))
    expect(requested()).toContain(url('heatmap', deckId))
    expect(screen.getByText('Reviews per week.')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Decks' })).not.toBeInTheDocument()
  })

  it('offers all decks when the chosen one is gone', async () => {
    mockStats(busy, { [url('overview', 'gone', 30)]: { status: 404 } })
    const user = userEvent.setup()
    renderApp('/statistics?deck=gone')

    await user.click(await screen.findByRole('button', { name: 'Show all decks' }))
    expect(await screen.findByText('Retention', { selector: 'dt' })).toBeInTheDocument()
  })

  it('reports a failure and lets the student retry', async () => {
    mockStats(busy, { [url('overview', null, 30)]: { status: 500 } })
    renderApp('/statistics')

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your statistics.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('requires a signed-in student', async () => {
    mockApi()
    renderApp('/statistics')

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeInTheDocument()
  })
})

describe('Dashboard', () => {
  it('shows what is due, the streak, retention and the calendar', async () => {
    mockStats(busy)
    renderApp('/')

    expect(await screen.findByText('5 cards to study today.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Start review' })).toHaveAttribute('href', '/review')
    expect(tile('Streak')).toHaveTextContent('4 days')
    expect(tile('Retention, last 30 days')).toHaveTextContent('75%')
    expect(await screen.findByRole('img', { name: /Review calendar/ })).toBeInTheDocument()
  })

  it('reminds the student to keep a streak that ended yesterday', async () => {
    mockStats({ ...busy, streak: { current: 3, longest: 3, studiedToday: false } })
    renderApp('/')

    expect(await screen.findByText('Review a card today to keep it')).toBeInTheDocument()
  })

  it('welcomes a new student', async () => {
    mockStats(sampleOverview())
    renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Your progress will appear here' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Start review' })).not.toBeInTheDocument()
  })
})
