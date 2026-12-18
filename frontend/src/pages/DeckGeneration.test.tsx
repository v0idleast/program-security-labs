import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { GenerationJob } from '../api/generation'
import { mockApi, session } from '../test/fetchMock'
import { deckId, sampleAiStatus, sampleCard, sampleDeck, sampleDocument, sampleJob } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const documentId = sampleDocument().id
const generateUrl = `/api/documents/${documentId}/generate`
const materialsPath = `/decks/${deckId}?tab=materials`

function calls(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => u === url && (init?.method ?? 'GET') === method)
}

function api(jobs: GenerationJob[] | (() => GenerationJob[]), extra: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({
    'POST /api/auth/refresh': session(),
    [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
    [`GET /api/decks/${deckId}/cards`]: { body: [] },
    [`GET /api/decks/${deckId}/documents`]: { body: [sampleDocument()] },
    [`GET /api/decks/${deckId}/generation-jobs`]: () => ({ body: typeof jobs === 'function' ? jobs() : jobs }),
    'GET /api/ai/status': { body: sampleAiStatus() },
    ...extra,
  })
}

async function openDialog() {
  const user = userEvent.setup()
  renderApp(materialsPath)
  await user.click(await screen.findByRole('button', { name: 'Generate cards' }))
  const dialog = await screen.findByRole('dialog', { name: 'Generate cards' })
  await within(dialog).findByLabelText('Number of cards')
  return { user, dialog: within(dialog) }
}

describe('Generate dialog', () => {
  it('starts an AI generation with the chosen model, kinds and count', async () => {
    const fetchMock = api([], { [`POST ${generateUrl}`]: { status: 202, body: sampleJob({ status: 'Queued' }) } })
    const { user, dialog } = await openDialog()

    expect(dialog.getByText(/Expected wait: about 50 s – 2 min/)).toBeInTheDocument()
    expect(dialog.getByText(/200 of 200 AI cards left today/)).toBeInTheDocument()
    await user.click(dialog.getByRole('radio', { name: /Qwen3 4B/ }))
    await user.click(dialog.getByRole('checkbox', { name: 'Multiple choice' }))
    await user.click(dialog.getByRole('button', { name: '5' }))
    await user.click(dialog.getByRole('button', { name: 'Generate with AI' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(JSON.parse(String(calls(fetchMock, 'POST', generateUrl)[0][1]?.body))).toEqual({ count: 5, kinds: ['Basic', 'Cloze'], generator: 'Auto', model: 'qwen3:4b' })
  })

  it('explains why AI is unavailable and offers rules under their own name', async () => {
    const fetchMock = api([], {
      'GET /api/ai/status': { body: sampleAiStatus({ isAvailable: false, reason: 'Ollama is not running, so the AI model cannot be used.' }) },
      [`POST ${generateUrl}`]: { status: 202, body: sampleJob({ status: 'Queued' }) },
    })
    const { user, dialog } = await openDialog()

    expect(dialog.getByText(/Ollama is not running/)).toBeInTheDocument()
    expect(dialog.getByRole('radio', { name: /^AI model/ })).toBeDisabled()
    expect(dialog.getByRole('radio', { name: /Rule-based \(no AI\)/ })).toBeChecked()
    expect(dialog.queryByRole('button', { name: /with AI/ })).not.toBeInTheDocument()
    expect(dialog.getByText(/fill-the-gap cards instead/)).toBeInTheDocument()
    await user.click(dialog.getByRole('button', { name: 'Create rule-based cards' }))

    await waitFor(() => expect(calls(fetchMock, 'POST', generateUrl)).toHaveLength(1))
    expect(JSON.parse(String(calls(fetchMock, 'POST', generateUrl)[0][1]?.body))).toMatchObject({ generator: 'RuleBased', model: null })
  })

  it('becomes usable after Ollama is started', async () => {
    let running = false
    api([], { 'GET /api/ai/status': () => ({ body: sampleAiStatus(running ? {} : { isAvailable: false, reason: 'Ollama is not running.' }) }) })
    const { user, dialog } = await openDialog()

    running = true
    await user.click(dialog.getByRole('button', { name: 'Check again' }))

    expect(await dialog.findByRole('button', { name: 'Generate with AI' })).toBeEnabled()
  })

  it('does not offer a model that is not installed, nor AI when the daily limit is used up', async () => {
    const models = sampleAiStatus().models
    api([], { 'GET /api/ai/status': { body: sampleAiStatus({ models: [{ ...models[0], isInstalled: false }, models[1]] }) } })
    const { dialog } = await openDialog()
    expect(dialog.getByRole('radio', { name: /Qwen3 8B/ })).toBeDisabled()
    expect(dialog.getByRole('radio', { name: /Qwen3 4B/ })).toBeChecked()
  })

  it('switches to rules when the daily limit is used up', async () => {
    api([], { 'GET /api/ai/status': { body: sampleAiStatus({ quota: { limit: 200, used: 200, remaining: 0 } }) } })
    const { dialog } = await openDialog()
    expect(dialog.getByText('You have used all 200 AI cards for today.')).toBeInTheDocument()
    expect(dialog.getByRole('button', { name: 'Create rule-based cards' })).toBeEnabled()
  })

  it('validates the count and kinds before sending', async () => {
    const fetchMock = api([])
    const { user, dialog } = await openDialog()
    const submit = dialog.getByRole('button', { name: 'Generate with AI' })

    await user.clear(dialog.getByLabelText('Number of cards'))
    await user.type(dialog.getByLabelText('Number of cards'), '31')
    expect(dialog.getByText('Enter a number from 1 to 30.')).toBeInTheDocument()
    expect(submit).toBeDisabled()
    await user.click(dialog.getByRole('button', { name: '10' }))
    for (const box of dialog.getAllByRole('checkbox')) await user.click(box)
    expect(dialog.getByText('Choose at least one kind.')).toBeInTheDocument()
    expect(submit).toBeDisabled()
    expect(calls(fetchMock, 'POST', generateUrl)).toHaveLength(0)
  })

  it('blocks a second generation and shows a refusal from the server', async () => {
    api([], { 'GET /api/ai/status': { body: sampleAiStatus({ activeJobId: 'other' }) } })
    const { dialog } = await openDialog()
    expect(dialog.getByRole('alert')).toHaveTextContent('already being generated')
    expect(dialog.getByRole('button', { name: 'Generate with AI' })).toBeDisabled()
  })

  it('keeps the dialog open with the reason when the start fails', async () => {
    api([], { [`POST ${generateUrl}`]: { status: 409, body: { detail: 'Cards are already being generated for you.' } } })
    const { user, dialog } = await openDialog()
    await user.click(dialog.getByRole('button', { name: 'Generate with AI' }))
    expect(await dialog.findByRole('alert')).toHaveTextContent('already being generated for you')
  })
})

describe('Generation progress and result', () => {
  it('shows progress, polls until finished and links to the drafts', async () => {
    let polls = 0
    api(() => (++polls < 3 ? [sampleJob({ aiCards: 4 })] : [sampleJob({ status: 'Succeeded', aiCards: 10 })]))
    renderApp(materialsPath)

    expect(await screen.findByRole('progressbar', { name: 'Cards generated' })).toHaveAttribute('aria-valuenow', '4')
    expect(screen.getByText(/4 of 10 cards · qwen3:8b/)).toBeInTheDocument()
    expect(screen.getByText(/About 1 min left/)).toBeInTheDocument()

    expect(await screen.findByText('10 AI cards added to your drafts.', {}, { timeout: 5000 })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Review drafts' })).toHaveAttribute('href', `/decks/${deckId}?tab=drafts`)
  })

  it('cancels a running generation', async () => {
    let cancelled = false
    const job = sampleJob({ aiCards: 3 })
    const fetchMock = api(() => [cancelled ? { ...job, status: 'Cancelled' } : job], {
      [`POST /api/generation-jobs/${job.id}/cancel`]: () => {
        cancelled = true
        return { body: { ...job, status: 'Cancelled' } }
      },
    })
    const user = userEvent.setup()
    renderApp(materialsPath)

    await user.click(await screen.findByRole('button', { name: 'Cancel generation' }))

    expect(await screen.findByText('Cancelled. 3 AI cards made before that are kept as drafts.')).toBeInTheDocument()
    expect(calls(fetchMock, 'POST', `/api/generation-jobs/${job.id}/cancel`)).toHaveLength(1)
  })

  it('explains a fallback with both counts until it is dismissed', async () => {
    api([sampleJob({ status: 'FallbackUsed', aiCards: 6, ruleCards: 2, fallbackReason: 'The AI model took too long to answer.' })])
    const user = userEvent.setup()
    renderApp(materialsPath)

    const notice = await screen.findByText(/took too long to answer/)
    expect(notice).toHaveTextContent('Rules without AI stepped in. Result: 6 AI cards and 2 rule-based cards.')
    expect(screen.getByRole('button', { name: 'Try again with AI' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Dismiss' }))
    expect(screen.queryByText(/took too long/)).not.toBeInTheDocument()
    expect(localStorage.getItem('studyforge.dismissedJobs')).toContain(sampleJob().id)
  })

  it.each([
    [sampleJob({ status: 'Failed', errorMessage: 'No new definitions.' }), 'No new definitions.'],
    [sampleJob({ status: 'Queued', jobsAhead: 2 }), 'Waiting: 2 generations ahead of yours'],
    [sampleJob({ status: 'Succeeded', aiCards: 8, discardedCards: 3 }), /Fewer than the 10 requested: 3 repeated or faulty cards were left out/],
    [sampleJob({ status: 'Succeeded', requestedGenerator: 'RuleBased', model: null, ruleCards: 2 }), '2 rule-based cards added to your drafts. That is all the rules found in this text.'],
  ])('describes job state %#', async (job, text) => {
    api([job])
    renderApp(materialsPath)
    expect(await screen.findByText(text)).toBeInTheDocument()
  })
})

describe('Drafts tab', () => {
  const ai = sampleCard({ id: 'd1', status: 'Draft', origin: 'Ai', provider: 'Ollama', model: 'qwen3:8b', chunkId: 'k1', front: 'AI question?' })
  const rule = sampleCard({ id: 'd2', status: 'Draft', origin: 'Rule', provider: 'RuleBased', chunkId: null, front: 'Rule question?' })

  function drafts(extra: Parameters<typeof mockApi>[0] = {}) {
    return api([], { [`GET /api/decks/${deckId}/cards?status=Draft`]: { body: [ai, rule] }, ...extra })
  }

  it('labels, filters and bulk-accepts drafts by source', async () => {
    const fetchMock = drafts({ 'POST /api/cards/bulk-accept': { body: { accepted: 1 } } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}?tab=drafts`)

    expect(within(await screen.findByRole('article', { name: 'AI question?' })).getByText('AI · qwen3:8b')).toBeInTheDocument()
    expect(within(screen.getByRole('article', { name: 'Rule question?' })).getByText('Rule-based · no AI')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Accept 1 AI card and 1 rule-based card' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: /^Rule-based/ }))
    expect(screen.queryByRole('article', { name: 'AI question?' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Accept 1 rule-based card' }))

    await waitFor(() => expect(calls(fetchMock, 'POST', '/api/cards/bulk-accept')).toHaveLength(1))
    expect(JSON.parse(String(calls(fetchMock, 'POST', '/api/cards/bulk-accept')[0][1]?.body))).toEqual({ deckId, cardIds: ['d2'] })
  })

  it('shows the source of a card, and no source button without one', async () => {
    drafts({
      'GET /api/cards/d1/source': { body: { documentId, documentName: 'lecture.pdf', chunkId: 'k1', order: 2, heading: 'Topic › Cells', text: 'Cells are units of life.' } },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}?tab=drafts`)

    const card = within(await screen.findByRole('article', { name: 'AI question?' }))
    await user.click(card.getByRole('button', { name: 'Show source' }))

    const source = within(await card.findByRole('region', { name: 'Source text' }))
    expect(await source.findByText('Cells are units of life.')).toBeInTheDocument()
    expect(source.getByText('Topic › Cells')).toBeInTheDocument()
    expect(within(screen.getByRole('article', { name: 'Rule question?' })).queryByRole('button', { name: 'Show source' })).not.toBeInTheDocument()
  })

  it('rejects a draft', async () => {
    const fetchMock = drafts({ 'POST /api/cards/d1/reject': { body: { ...ai, status: 'Rejected' } } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}?tab=drafts`)
    await user.click(within(await screen.findByRole('article', { name: 'AI question?' })).getByRole('button', { name: 'Reject' }))
    await waitFor(() => expect(calls(fetchMock, 'POST', '/api/cards/d1/reject')).toHaveLength(1))
  })

  it('points to the materials when there are no drafts', async () => {
    api([], { [`GET /api/decks/${deckId}/cards?status=Draft`]: { body: [] } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}?tab=drafts`)
    await user.click(await screen.findByRole('button', { name: 'Open materials' }))
    expect(await screen.findByRole('article', { name: 'cell-membrane-uk.pdf' })).toBeInTheDocument()
  })
})
