import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, session } from '../test/fetchMock'
import { deckId, queueRoute, sampleCard, sampleDeck, sampleDueCard, sampleQueue } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const draft = sampleCard({ id: 'draft-1', status: 'Draft', origin: 'Ai', provider: 'Ollama', model: 'qwen3:8b', front: 'Generated question?', back: 'Generated answer' })
const manual = sampleCard()

function calls(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => u === url && (init?.method ?? 'GET') === method)
}

describe('DeckPage', () => {
  it('shows deck details, counts and cards with actions per status', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [draft, manual] },
    })
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
    expect(screen.getByText('BIO-101')).toBeInTheDocument()

    const draftCard = await screen.findByRole('article', { name: 'Generated question?' })
    expect(within(draftCard).getByText('Draft')).toBeInTheDocument()
    expect(within(draftCard).getByText('AI · qwen3:8b')).toBeInTheDocument()
    expect(within(draftCard).getByRole('button', { name: 'Accept' })).toBeInTheDocument()
    expect(within(draftCard).getByRole('button', { name: 'Reject' })).toBeInTheDocument()

    const manualCard = screen.getByRole('article', { name: 'What is a cell?' })
    expect(within(manualCard).getByRole('button', { name: 'Suspend' })).toBeInTheDocument()
    expect(within(manualCard).getByRole('link', { name: 'Edit' })).toHaveAttribute('href', `/decks/${deckId}/cards/${manual.id}/edit`)
    expect(screen.getByRole('button', { name: 'Review 1 draft' })).toBeInTheDocument()
  })

  it('accepts a draft and reloads the cards', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [draft] },
      'POST /api/cards/draft-1/accept': { body: { ...draft, status: 'New' } },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: 'Accept' }))

    await waitFor(() => expect(calls(fetchMock, 'GET', `/api/decks/${deckId}/cards`).length).toBeGreaterThan(1))
    expect(calls(fetchMock, 'POST', '/api/cards/draft-1/accept')).toHaveLength(1)
  })

  it('filters cards by status', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [draft, manual] },
      [`GET /api/decks/${deckId}/cards?status=Suspended`]: { body: [] },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: /^Suspended/ }))

    expect(await screen.findByText('No cards with status Suspended.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Suspended/ })).toHaveAttribute('aria-pressed', 'true')
    expect(calls(fetchMock, 'GET', `/api/decks/${deckId}/cards?status=Suspended`)).toHaveLength(1)
  })

  it('shows a conflict message from the server', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [manual] },
      [`POST /api/cards/${manual.id}/suspend`]: { status: 409, body: { detail: "Card in state 'Suspended' cannot perform 'Suspend'." } },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: 'Suspend' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('cannot perform')
  })

  it('makes archived decks read-only and offers restore', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck({ isArchived: true }) },
      [`GET /api/decks/${deckId}/cards`]: { body: [draft] },
    })
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByText(/archived and read-only/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Restore' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Add card' })).not.toBeInTheDocument()
    await screen.findByRole('article', { name: 'Generated question?' })
    expect(screen.queryByRole('button', { name: 'Accept' })).not.toBeInTheDocument()
  })

  it('deletes the deck after confirmation and returns to the list', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [] },
      [`DELETE /api/decks/${deckId}`]: { status: 204 },
      'GET /api/decks': { body: [] },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: 'Delete' }))
    const dialog = screen.getByRole('dialog', { name: 'Delete “Cell biology”?' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete deck' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Decks' })).toBeInTheDocument()
    expect(calls(fetchMock, 'DELETE', `/api/decks/${deckId}`)).toHaveLength(1)
  })

  it('closes the confirmation with Escape without deleting', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [] },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: 'Delete' }))
    await user.keyboard('{Escape}')

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(calls(fetchMock, 'DELETE', `/api/decks/${deckId}`)).toHaveLength(0)
  })

  it('shows not found for a deck of another user', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { status: 404, body: { title: 'Resource not found' } },
      [`GET /api/decks/${deckId}/cards`]: { status: 404, body: {} },
    })
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
  })

  it('offers a study session with the number of cards to review', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [manual] },
      [queueRoute(deckId)]: { body: sampleQueue([sampleDueCard()]) },
    })
    renderApp(`/decks/${deckId}`)

    const study = await screen.findByRole('link', { name: /Study now/ })
    expect(study).toHaveTextContent('Study now1')
    expect(study).toHaveAttribute('href', `/review?deck=${deckId}`)
  })

  it('says when nothing is due', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [manual] },
      [queueRoute(deckId)]: { body: sampleQueue([]) },
    })
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByText('Nothing to study now')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: /Study now/ })).not.toBeInTheDocument()
  })

  it('shows what an imported file says about the author only as a claim', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: {
        body: [sampleCard({ origin: 'Ai', provider: 'Ollama', model: 'qwen3:8b', isImported: true }), sampleCard({ id: 'c2', origin: 'Ai', provider: 'Ollama', model: 'qwen3:4b' })],
      },
    })
    renderApp(`/decks/${deckId}`)

    expect(await screen.findByText('From a file, not verified: AI · qwen3:8b')).toBeInTheDocument()
    expect(screen.getByText('AI · qwen3:4b')).toBeInTheDocument()
  })
})
