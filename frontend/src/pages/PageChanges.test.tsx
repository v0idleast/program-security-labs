import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { mockApi, session } from '../test/fetchMock'
import { deckId, queueRoute, sampleCard, sampleDeck, sampleDueCard, sampleQueue } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const card = sampleCard()
const routes = {
  'POST /api/auth/refresh': session(),
  'GET /api/decks': { body: [sampleDeck()] },
  'GET /api/decks?archived=false': { body: [sampleDeck()] },
  [`GET /api/decks/${deckId}`]: { body: sampleDeck({ cardCount: 120 }) },
  [`GET /api/decks/${deckId}/cards`]: { body: Array.from({ length: 120 }, (_, i) => ({ ...card, id: `c${i}`, front: `Question ${i + 1}` })) },
  [queueRoute(deckId)]: { body: sampleQueue([]) },
  [queueRoute()]: { body: sampleQueue([sampleDueCard(), sampleDueCard({ cardId: 'card-2', front: 'Second question' })]) },
  'POST /api/reviews': { body: {} },
}

describe('Moving between pages', () => {
  it('names the window after the page and moves the focus to its content', async () => {
    mockApi(routes)
    const user = userEvent.setup()
    renderApp('/decks')
    await waitFor(() => expect(document.title).toBe('Decks · StudyForge'))

    await user.click(await screen.findByRole('link', { name: 'Review' }))

    await waitFor(() => expect(document.title).toBe('Review · StudyForge'))
    expect(screen.getByRole('main')).toHaveFocus()
  })

  it('offers to skip the menu', async () => {
    mockApi(routes)
    const user = userEvent.setup()
    renderApp('/decks')
    await screen.findByRole('link', { name: 'Review' })

    await user.tab()
    expect(screen.getByRole('link', { name: 'Skip to content' })).toHaveFocus()
    await user.keyboard('{Enter}')
    expect(screen.getByRole('main')).toHaveFocus()
  })
})

describe('Long card lists', () => {
  it('show one page at a time and start again with another filter', async () => {
    mockApi({ ...routes, [`GET /api/decks/${deckId}/cards?status=New`]: { body: [{ ...card, front: 'Only new card' }] } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByText('Question 1')).toBeInTheDocument()
    expect(screen.getAllByRole('article')).toHaveLength(50)
    expect(screen.getByText('120 cards · page 1 of 3')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Next' }))
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(screen.getAllByRole('article')).toHaveLength(20)
    expect(screen.getByText('Question 120')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: /^New/ }))
    expect(await screen.findByText('Only new card')).toBeInTheDocument()
  })

  it('switches tabs with the arrow keys', async () => {
    mockApi({ ...routes, [`GET /api/decks/${deckId}/quizzes`]: { body: [] } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)
    const cards = await screen.findByRole('tab', { name: 'Cards' })

    cards.focus()
    await user.keyboard('{End}')
    expect(screen.getByRole('tab', { name: 'Quizzes' })).toHaveFocus()
    expect(screen.getByRole('tab', { name: 'Quizzes' })).toHaveAttribute('aria-selected', 'true')
    await user.keyboard('{ArrowRight}')
    expect(screen.getByRole('tab', { name: 'Cards' })).toHaveFocus()
    expect(screen.getByRole('tab', { name: 'Quizzes' })).toHaveAttribute('tabindex', '-1')
  })
})

describe('Review for screen readers', () => {
  it('moves the focus to the answer and then to the next card', async () => {
    mockApi(routes)
    const user = userEvent.setup()
    renderApp('/review')

    await user.click(await screen.findByRole('button', { name: /Show answer/ }))
    expect(screen.getByRole('region', { name: 'Answer' })).toHaveFocus()
    await user.keyboard('3')
    expect(await screen.findByText('Second question')).toBeInTheDocument()
    expect(screen.getByRole('article', { name: 'Flashcard' })).toHaveFocus()
  })
})

describe('A server that cannot be reached', () => {
  it('does not sign the student out', async () => {
    let refreshes = 0
    const fetchMock = mockApi({ ...routes, 'GET /api/groups': { status: 401, body: {} } })
    const answer = fetchMock.getMockImplementation()!
    fetchMock.mockImplementation(async (input, init) => {
      if (String(input) === '/api/auth/refresh' && refreshes++ > 0) throw new TypeError('Failed to fetch')
      return answer(input, init)
    })
    vi.stubGlobal('fetch', fetchMock)
    const user = userEvent.setup()
    renderApp('/decks')

    await user.click(await screen.findByRole('link', { name: 'Groups' }))

    await waitFor(() => expect(refreshes).toBeGreaterThan(1))
    expect(await screen.findByRole('button', { name: 'Try again' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument()
  })
})
