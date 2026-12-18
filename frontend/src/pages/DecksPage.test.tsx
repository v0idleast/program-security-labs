import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, session } from '../test/fetchMock'
import { deckId, sampleDeck } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

describe('DecksPage', () => {
  it('lists decks with card counts and pending drafts, and filters by search', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      'GET /api/decks': { body: [sampleDeck(), sampleDeck({ id: 'other', title: 'Chemistry', subject: null, tags: [], cardCounts: { ...sampleDeck().cardCounts, Draft: 0 } })] },
    })
    const user = userEvent.setup()
    renderApp('/decks')

    const biology = await screen.findByRole('link', { name: /Cell biology/ })
    expect(biology).toHaveAttribute('href', `/decks/${deckId}`)
    expect(within(biology).getByText('1 to review')).toBeInTheDocument()
    expect(within(biology).getByText('#exam')).toBeInTheDocument()

    await user.type(screen.getByRole('searchbox', { name: 'Search decks' }), 'chem')
    expect(screen.queryByRole('link', { name: /Cell biology/ })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Chemistry/ })).toBeInTheDocument()
  })

  it('shows an empty state and the archived tab', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      'GET /api/decks': { body: [] },
      'GET /api/decks?archived=true': { body: [sampleDeck({ isArchived: true, title: 'Old course' })] },
    })
    const user = userEvent.setup()
    renderApp('/decks')

    expect(await screen.findByText('No decks yet')).toBeInTheDocument()
    await user.click(screen.getByRole('tab', { name: 'Archived' }))
    expect(await screen.findByRole('link', { name: /Old course/ })).toBeInTheDocument()
    expect(fetchMock.mock.calls.some(([url]) => url === '/api/decks?archived=true')).toBe(true)
  })

  it('shows an error with retry when loading fails', async () => {
    mockApi({ 'POST /api/auth/refresh': session(), 'GET /api/decks': { status: 500, body: {} } })
    renderApp('/decks')

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your decks.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('validates and creates a deck, then opens it', async () => {
    const created = sampleDeck({ cardCount: 0, cardCounts: { Draft: 0, New: 0, Learning: 0, Mature: 0, Suspended: 0, Rejected: 0 } })
    const fetchMock = mockApi({
      'POST /api/auth/refresh': session(),
      'GET /api/decks': { body: [] },
      'POST /api/decks': { status: 201, body: created },
      [`GET /api/decks/${deckId}`]: { body: created },
      [`GET /api/decks/${deckId}/cards`]: { body: [] },
    })
    const user = userEvent.setup()
    renderApp('/decks')

    await user.click(await screen.findByRole('button', { name: 'New deck' }))
    const dialog = screen.getByRole('dialog', { name: 'New deck' })
    await user.click(within(dialog).getByRole('button', { name: 'Create deck' }))
    expect(within(dialog).getByText('Give the deck a title.')).toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Title'), 'Cell biology')
    await user.type(within(dialog).getByLabelText('Tags (optional)'), 'Exam, exam, cells')
    await user.click(within(dialog).getByRole('button', { name: 'Create deck' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
    const call = fetchMock.mock.calls.find(([url, init]) => url === '/api/decks' && init?.method === 'POST')
    expect(JSON.parse(call![1]!.body as string)).toEqual({ title: 'Cell biology', subject: null, tags: ['exam', 'cells'] })
  })

  it('shows server field errors next to the field', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      'GET /api/decks': { body: [] },
      'POST /api/decks': { status: 400, body: { title: 'One or more validation errors occurred.', errors: { tags: ['Use at most 10 tags.'] } } },
    })
    const user = userEvent.setup()
    renderApp('/decks')

    await user.click(await screen.findByRole('button', { name: 'New deck' }))
    await user.type(screen.getByLabelText('Title'), 'T')
    await user.click(screen.getByRole('button', { name: 'Create deck' }))

    expect(await screen.findByText('Use at most 10 tags.')).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('redirects guests to sign in', async () => {
    mockApi()
    renderApp('/decks')

    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
  })
})
