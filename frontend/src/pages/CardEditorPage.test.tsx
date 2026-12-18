import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, session } from '../test/fetchMock'
import { deckId, sampleCard, sampleDeck } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

function base(extra: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({
    'POST /api/auth/refresh': session(),
    [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
    [`GET /api/decks/${deckId}/cards`]: { body: [] },
    ...extra,
  })
}

function postedBody(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  const call = fetchMock.mock.calls.find(([u, init]) => u === url && init?.method === method)
  return JSON.parse(call![1]!.body as string) as unknown
}

describe('CardEditorPage', () => {
  it('creates a basic card and returns to the deck', async () => {
    const fetchMock = base({ 'POST /api/cards': { status: 201, body: sampleCard() } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}/cards/new`)

    await user.click(await screen.findByRole('button', { name: 'Add card' }))
    expect(screen.getByText('Enter the question.')).toBeInTheDocument()

    await user.type(screen.getByLabelText('Question'), 'What is a cell?')
    await user.type(screen.getByLabelText('Answer'), 'The basic unit of life')
    const preview = screen.getByRole('complementary', { name: 'Preview' })
    expect(within(preview).getByText('What is a cell?')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Add card' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
    expect(postedBody(fetchMock, 'POST', '/api/cards')).toEqual({
      deckId,
      content: { kind: 'Basic', question: 'What is a cell?', answer: 'The basic unit of life' },
      explanation: null,
    })
  })

  it('validates cloze syntax and previews the gaps', async () => {
    const fetchMock = base({ 'POST /api/cards': { status: 201, body: sampleCard() } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}/cards/new`)

    await user.click(await screen.findByRole('radio', { name: /Cloze/ }))
    const text = screen.getByLabelText('Text with gaps')
    await user.type(text, 'Water is H2O')
    await user.click(screen.getByRole('button', { name: 'Add card' }))
    expect(screen.getByText(/Add at least one gap/)).toBeInTheDocument()

    // Select "H2O" and turn it into a gap with the helper button.
    ;(text as HTMLTextAreaElement).setSelectionRange(9, 12)
    await user.click(screen.getByRole('button', { name: 'Make gap from selection' }))
    expect(text).toHaveValue('Water is {{c1::H2O}}')
    const preview = screen.getByRole('complementary', { name: 'Preview' })
    expect(within(preview).getByText('Water is [...]')).toBeInTheDocument()
    expect(within(preview).getByText('Water is H2O')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Add & write another' }))
    expect(await screen.findByText('Card added. Write the next one.')).toBeInTheDocument()
    expect(screen.getByLabelText('Text with gaps')).toHaveValue('')
    expect(postedBody(fetchMock, 'POST', '/api/cards')).toEqual({ deckId, content: { kind: 'Cloze', text: 'Water is {{c1::H2O}}' }, explanation: null })
  })

  it('builds multiple-choice options and sends the correct index', async () => {
    const fetchMock = base({ 'POST /api/cards': { status: 201, body: sampleCard() } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}/cards/new`)

    await user.click(await screen.findByRole('radio', { name: /Multiple choice/ }))
    await user.type(screen.getByLabelText('Question'), '2 + 2?')
    await user.type(screen.getByLabelText('Option A'), '3')
    await user.type(screen.getByLabelText('Option B'), '4')
    await user.click(screen.getByRole('button', { name: 'Add option' }))
    await user.type(screen.getByLabelText('Option C'), '5')
    await user.click(screen.getByRole('radio', { name: 'Option B is correct' }))
    await user.click(screen.getByRole('button', { name: 'Add card' }))

    await screen.findByRole('heading', { level: 1, name: 'Cell biology' })
    expect(postedBody(fetchMock, 'POST', '/api/cards')).toEqual({
      deckId,
      content: { kind: 'MultipleChoice', question: '2 + 2?', options: ['3', '4', '5'], correctIndex: 1 },
      explanation: null,
    })
  })

  it('shows server field errors', async () => {
    base({ 'POST /api/cards': { status: 400, body: { errors: { question: ['Use at most 1000 characters.'] } } } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}/cards/new`)

    await user.type(await screen.findByLabelText('Question'), 'Q')
    await user.type(screen.getByLabelText('Answer'), 'A')
    await user.click(screen.getByRole('button', { name: 'Add card' }))

    expect(await screen.findByText('Use at most 1000 characters.')).toBeInTheDocument()
  })

  it('edits an existing card with its kind locked', async () => {
    const card = sampleCard({ kind: 'Cloze', content: { kind: 'Cloze', text: '{{c1::Kyiv}} is a capital' }, explanation: 'Geography' })
    const fetchMock = base({
      [`GET /api/cards/${card.id}`]: { body: card },
      [`PUT /api/cards/${card.id}`]: { body: card },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}/cards/${card.id}/edit`)

    const text = await screen.findByLabelText('Text with gaps')
    expect(text).toHaveValue('{{c1::Kyiv}} is a capital')
    expect(screen.getByRole('radio', { name: /Basic/ })).toBeDisabled()
    await user.clear(text)
    await user.type(text, '{{{{c1::Lviv}} is a city')
    await user.click(screen.getByRole('button', { name: 'Save changes' }))

    await screen.findByRole('heading', { level: 1, name: 'Cell biology' })
    expect(postedBody(fetchMock, 'PUT', `/api/cards/${card.id}`)).toEqual({
      content: { kind: 'Cloze', text: '{{c1::Lviv}} is a city' },
      explanation: 'Geography',
    })
  })

  it('does not offer the editor for an archived deck', async () => {
    base({ [`GET /api/decks/${deckId}`]: { body: sampleDeck({ isArchived: true }) } })
    renderApp(`/decks/${deckId}/cards/new`)

    expect(await screen.findByText(/archived/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add card' })).not.toBeInTheDocument()
  })
})
