import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ImportResult } from '../api/transfer'
import { mockApi, session, type MockReply } from '../test/fetchMock'
import { deckId, sampleDeck } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const file = new File(['question,answer\nQ,A'], 'cards.csv', { type: 'text/csv' })

function result(overrides: Partial<ImportResult> = {}): ImportResult {
  return {
    dryRun: true,
    deckId: null,
    deckTitle: 'cards',
    cards: 2,
    drafts: 0,
    duplicates: 1,
    invalid: 1,
    problems: [{ position: 'Row 4', message: 'answer: This field is required.' }],
    preview: [{ kind: 'Basic', front: 'Що таке осмос?', back: 'Дифузія води' }],
    ...overrides,
  }
}

function form(init: RequestInit | undefined) {
  return Object.fromEntries(init!.body as FormData)
}

/** Answers the check with `check` and the import itself with `imported`. */
function importApi(check: MockReply, imported: MockReply = { status: 201, body: result({ dryRun: false, deckId }) }) {
  return mockApi({
    'POST /api/auth/refresh': session(),
    'GET /api/decks': { body: [] },
    [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
    [`GET /api/decks/${deckId}/cards`]: { body: [] },
    'POST /api/decks/import': (init) => (form(init).dryRun === 'true' ? check : imported),
  })
}

function imports(fetchMock: ReturnType<typeof mockApi>) {
  return fetchMock.mock.calls.filter(([url]) => url === '/api/decks/import').map(([, init]) => form(init))
}

async function openImport(path = '/decks') {
  const user = userEvent.setup({ applyAccept: false })
  renderApp(path)
  if (path === '/decks') await user.click(await screen.findByRole('button', { name: 'Import' }))
  else {
    await user.click(await screen.findByRole('button', { name: 'Import / export' }))
    await user.click(screen.getByRole('button', { name: 'Import cards' }))
  }
  return user
}

describe('Import', () => {
  it('checks the file first, then imports it into a new deck', async () => {
    const fetchMock = importApi({ body: result() })
    const user = await openImport()
    expect(within(screen.getByRole('dialog')).getByRole('button', { name: 'Import' })).toBeDisabled()

    await user.upload(screen.getByLabelText('File to import'), file)

    expect(await screen.findByText(/can be imported/)).toHaveTextContent('2 cards can be imported; 1 duplicate and 1 card with errors will be skipped.')
    expect(screen.getByText('Що таке осмос?')).toBeInTheDocument()
    expect(screen.getByText('answer: This field is required.', { exact: false })).toHaveTextContent('Row 4')
    expect(imports(fetchMock)).toHaveLength(1)

    const title = screen.getByLabelText('Deck title')
    expect(title).toHaveValue('cards')
    await user.clear(title)
    await user.click(screen.getByRole('button', { name: 'Import 2 cards' }))
    expect(screen.getByText('Give the deck a title.')).toBeInTheDocument()
    await user.type(title, 'Хімія')
    await user.click(screen.getByRole('button', { name: 'Import 2 cards' }))

    expect(await screen.findByRole('dialog', { name: 'Import finished' })).toHaveTextContent('2 cards added to “cards”, 1 duplicate and 1 card with errors skipped.')
    expect(imports(fetchMock).map(({ dryRun, title: sent, deckId: target }) => [dryRun, sent, target])).toEqual([
      ['true', undefined, undefined],
      ['false', 'Хімія', undefined],
    ])
    await user.click(screen.getByRole('button', { name: 'Open deck' }))
    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
  })

  it('imports into the open deck', async () => {
    const fetchMock = importApi({ body: result({ deckId, deckTitle: 'Cell biology' }) }, { body: result({ dryRun: false, deckId, deckTitle: 'Cell biology', drafts: 1 }) })
    const user = await openImport(`/decks/${deckId}`)

    await user.upload(screen.getByLabelText('File to import'), file)
    await user.click(await screen.findByRole('button', { name: 'Import 2 cards' }))

    expect(await screen.findByText(/came in as drafts/)).toBeInTheDocument()
    expect(imports(fetchMock).every((f) => f.deckId === deckId && f.title === undefined)).toBe(true)
    await user.click(screen.getByRole('button', { name: 'Done' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('refuses wrong files without sending them', async () => {
    const fetchMock = importApi({ body: result() })
    const user = await openImport()

    await user.upload(screen.getByLabelText('File to import'), new File(['x'], 'deck.xlsx'))

    expect(screen.getByRole('alert')).toHaveTextContent('Choose a .json or .csv file.')
    expect(imports(fetchMock)).toHaveLength(0)
  })

  it('shows what the server says about the file, and lets another one be chosen', async () => {
    let reply: MockReply = { status: 400, body: { title: 'One or more validation errors occurred.', errors: { file: ['The file is not valid JSON (problem in line 3).'] } } }
    mockApi({ 'POST /api/auth/refresh': session(), 'GET /api/decks': { body: [] }, 'POST /api/decks/import': () => reply })
    const user = await openImport()

    await user.upload(screen.getByLabelText('File to import'), new File(['{'], 'a.json'))
    expect(await screen.findByRole('alert')).toHaveTextContent('problem in line 3')
    expect(within(screen.getByRole('dialog')).getByRole('button', { name: 'Import' })).toBeDisabled()

    reply = { body: result({ duplicates: 0, invalid: 0, problems: [] }) }
    await user.upload(screen.getByLabelText('File to import'), file)
    expect(await screen.findByText(/can be imported\./)).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('does not import when everything is a duplicate', async () => {
    importApi({ body: result({ cards: 0, duplicates: 3, invalid: 0, problems: [], preview: [] }) })
    const user = await openImport()

    await user.upload(screen.getByLabelText('File to import'), file)

    expect(await screen.findByText('There is nothing new to import: 3 duplicates.')).toBeInTheDocument()
    expect(within(screen.getByRole('dialog')).getByRole('button', { name: 'Import' })).toBeDisabled()
  })
})

describe('Export', () => {
  afterEach(() => vi.restoreAllMocks())

  it('downloads the deck and says what is kept', async () => {
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    URL.createObjectURL = vi.fn(() => 'blob:deck')
    URL.revokeObjectURL = vi.fn()
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
      [`GET /api/decks/${deckId}/cards`]: { body: [] },
      [`GET /api/decks/${deckId}/export?format=csv`]: { body: {} },
      [`GET /api/decks/${deckId}/export?format=json`]: { status: 404, body: { title: 'Resource not found' } },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)
    await user.click(await screen.findByRole('button', { name: 'Import / export' }))
    const dialog = screen.getByRole('dialog', { name: 'Import / export' })
    expect(dialog).toHaveTextContent('Not kept: your learning progress')

    await user.click(within(dialog).getByRole('button', { name: 'Download as Table (CSV)' }))
    await waitFor(() => expect(click).toHaveBeenCalledOnce())
    expect((click.mock.instances[0] as unknown as HTMLAnchorElement).download).toBe('Cell biology.csv')

    await user.click(within(dialog).getByRole('button', { name: /JSON/ }))
    expect(await within(dialog).findByRole('alert')).toHaveTextContent('Resource not found')
  })

  it('offers no import into an archived deck', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck({ isArchived: true }) },
      [`GET /api/decks/${deckId}/cards`]: { body: [] },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)
    await user.click(await screen.findByRole('button', { name: 'Import / export' }))

    expect(screen.getByRole('button', { name: 'Download as Table (CSV)' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Import cards' })).not.toBeInTheDocument()
  })
})
