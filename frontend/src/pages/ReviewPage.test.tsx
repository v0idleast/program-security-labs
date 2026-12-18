import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, session } from '../test/fetchMock'
import { deckId, queueRoute, sampleDeck, sampleDueCard, sampleQueue } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const basic = sampleDueCard()
const due = sampleDueCard({
  cardId: 'card-2',
  front: 'Powerhouse of the cell?',
  back: 'Mitochondrion',
  content: { kind: 'Basic', question: 'Powerhouse of the cell?', answer: 'Mitochondrion' },
  status: 'Learning',
  isNew: false,
  intervalDays: 6,
  repetitions: 2,
  dueAt: '2026-12-01T08:00:00Z',
  grades: [
    { grade: 1, intervalDays: 1 },
    { grade: 3, intervalDays: 13 },
    { grade: 4, intervalDays: 15 },
    { grade: 5, intervalDays: 15 },
  ],
})

function posts(fetchMock: ReturnType<typeof mockApi>) {
  return fetchMock.mock.calls
    .filter(([url, init]) => url === '/api/reviews' && init?.method === 'POST')
    .map(([, init]) => JSON.parse(String(init?.body)) as { cardId: string; grade: number; elapsedMs: number })
}

const ok = (init: RequestInit | undefined) => {
  const body = JSON.parse(String(init?.body)) as { cardId: string; grade: number }
  return { body: { cardId: body.cardId, grade: body.grade, status: 'Learning', previousIntervalDays: 0, intervalDays: 1, easeFactor: 2.5, repetitions: 1, dueAt: '2026-12-02T09:00:00Z' } }
}

describe('ReviewPage', () => {
  it('reveals with Space, grades with number keys and walks through the queue', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [queueRoute()]: { body: sampleQueue([due, basic]) },
      'POST /api/reviews': ok,
    })
    const user = userEvent.setup()
    renderApp('/review')

    expect(await screen.findByText('Powerhouse of the cell?')).toBeInTheDocument()
    expect(screen.getByText('Card', { exact: false })).toHaveTextContent('Card 1 of 2')
    expect(screen.getByRole('progressbar', { name: 'Session progress' })).toHaveAttribute('aria-valuenow', '0')
    expect(screen.queryByText('Mitochondrion')).not.toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'How well did you remember?' })).not.toBeInTheDocument()

    await user.keyboard(' ')
    expect(screen.getByText('Mitochondrion')).toBeInTheDocument()
    const grades = screen.getByRole('group', { name: 'How well did you remember?' })
    expect(within(grades).getByRole('button', { name: 'Good, next review in 15 days' })).toHaveTextContent('15d')
    expect(within(grades).getByRole('button', { name: 'Again, next review in 1 day' })).toBeInTheDocument()

    await user.keyboard('3')
    expect(await screen.findByText('What is a cell?')).toBeInTheDocument()
    expect(posts(fetchMock)).toEqual([expect.objectContaining({ cardId: 'card-2', grade: 4 })])
    expect(posts(fetchMock)[0].elapsedMs).toBeGreaterThanOrEqual(0)
    expect(screen.getByRole('progressbar', { name: 'Session progress' })).toHaveAttribute('aria-valuenow', '1')

    await user.click(screen.getByRole('button', { name: /Show answer/ }))
    await user.click(screen.getByRole('button', { name: /^Again/ }))

    expect(await screen.findByRole('heading', { name: 'Session complete' })).toBeInTheDocument()
    expect(screen.getByText('50%')).toBeInTheDocument()
    expect(posts(fetchMock).map((p) => p.grade)).toEqual([4, 1])
  })

  it('sends a grade only once even when the key is pressed repeatedly', async () => {
    let release: () => void = () => {}
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [queueRoute()]: { body: sampleQueue([basic, due]) },
      'POST /api/reviews': ok,
    })
    const original = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/reviews') await new Promise<void>((resolve) => (release = resolve))
      return original(input, init)
    })
    const user = userEvent.setup()
    renderApp('/review')

    await screen.findByText('What is a cell?')
    await user.keyboard(' ')
    await user.keyboard('3')
    await user.keyboard('3')
    await user.keyboard('4')
    expect(screen.getByRole('button', { name: /^Good/ })).toBeDisabled()
    release()

    expect(await screen.findByText('Powerhouse of the cell?')).toBeInTheDocument()
    expect(posts(fetchMock)).toHaveLength(1)
  })

  it('skips a card the server reports as already reviewed', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [queueRoute()]: { body: sampleQueue([basic, due]) },
      'POST /api/reviews': { status: 409, body: { title: 'Conflict', detail: 'This card is not due until 2026-12-02.' } },
    })
    const user = userEvent.setup()
    renderApp('/review')

    await screen.findByText('What is a cell?')
    await user.keyboard(' 3')

    expect(await screen.findByText('Powerhouse of the cell?')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Skipped a card: This card is not due until 2026-12-02.')
  })

  it('keeps the card and lets the student retry after a server error', async () => {
    let fail = true
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [queueRoute()]: { body: sampleQueue([basic]) },
      'POST /api/reviews': (init) => (fail ? { status: 500, body: { title: 'Error' } } : ok(init)),
    })
    const user = userEvent.setup()
    renderApp('/review')

    await screen.findByText('What is a cell?')
    await user.keyboard(' 4')
    expect(await screen.findByRole('alert')).toHaveTextContent('could not be saved')
    expect(screen.getByText('What is a cell?')).toBeInTheDocument()

    fail = false
    await user.click(screen.getByRole('button', { name: /^Easy/ }))
    expect(await screen.findByRole('heading', { name: 'Session complete' })).toBeInTheDocument()
    expect(posts(fetchMock)).toHaveLength(2)
  })

  it('shows multiple-choice options and marks the chosen and correct answers', async () => {
    const mc = sampleDueCard({
      kind: 'MultipleChoice',
      front: 'Largest organelle?',
      back: 'Nucleus',
      content: { kind: 'MultipleChoice', question: 'Largest organelle?', options: ['Ribosome', 'Nucleus'], correctIndex: 1 },
    })
    mockApi({ 'POST /api/auth/refresh': session(), [queueRoute()]: { body: sampleQueue([mc]) } })
    const user = userEvent.setup()
    renderApp('/review')

    await user.click(await screen.findByRole('button', { name: 'A. Ribosome' }))

    expect(screen.getByText('Not quite.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'B. Nucleus — correct answer' })).toBeDisabled()
    expect(screen.getByRole('group', { name: 'How well did you remember?' })).toBeInTheDocument()
  })

  it('hides cloze answers until the card is revealed', async () => {
    const cloze = sampleDueCard({
      kind: 'Cloze',
      front: '[...] is the capital of Ukraine.',
      back: 'Kyiv is the capital of Ukraine.',
      content: { kind: 'Cloze', text: '{{c1::Kyiv}} is the capital of Ukraine.' },
    })
    mockApi({ 'POST /api/auth/refresh': session(), [queueRoute()]: { body: sampleQueue([cloze]) } })
    const user = userEvent.setup()
    renderApp('/review')

    const question = await screen.findByRole('region', { name: 'Question' })
    expect(within(question).queryByText('Kyiv')).not.toBeInTheDocument()
    expect(within(question).getByText('(gap)')).toBeInTheDocument()

    await user.keyboard('{Enter}')
    expect(within(question).getByText('Kyiv').tagName).toBe('MARK')
  })

  it('says when nothing is due and when the new-card limit is used up', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [queueRoute(deckId)]: { body: sampleQueue([], { newCardsLeftToday: 0 }) },
    })
    renderApp(`/review?deck=${deckId}`)

    expect(await screen.findByRole('heading', { name: 'All caught up!' })).toBeInTheDocument()
    await waitFor(() => expect(screen.getByText(/No cards in Cell biology are due/)).toBeInTheDocument())
    expect(screen.getByText(/today's 20 new cards/)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Back to deck' })).toHaveAttribute('href', `/decks/${deckId}`)
  })
})
