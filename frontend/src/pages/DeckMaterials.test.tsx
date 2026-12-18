import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { StudyDocument } from '../api/documents'
import { mockApi, session } from '../test/fetchMock'
import { deckId, sampleDeck, sampleDocument } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const listUrl = `/api/decks/${deckId}/documents`
const materialsPath = `/decks/${deckId}?tab=materials`

function calls(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => u === url && (init?.method ?? 'GET') === method)
}

function file(name: string, content = 'Lecture notes about the cell membrane.', size?: number) {
  const result = new File([content], name)
  if (size !== undefined) Object.defineProperty(result, 'size', { value: size })
  return result
}

function api(documents: StudyDocument[] | (() => StudyDocument[]), extra: Parameters<typeof mockApi>[0] = {}) {
  return mockApi({
    'POST /api/auth/refresh': session(),
    [`GET /api/decks/${deckId}`]: { body: sampleDeck() },
    [`GET /api/decks/${deckId}/cards`]: { body: [] },
    [`GET ${listUrl}`]: () => ({ body: typeof documents === 'function' ? documents() : documents }),
    ...extra,
  })
}

describe('Deck materials', () => {
  it('opens from the Materials tab and lists documents with their state', async () => {
    api([
      sampleDocument(),
      sampleDocument({ id: 'f2', fileName: 'scan.pdf', status: 'Failed', errorMessage: 'This PDF has no text layer.', chunkCount: 0 }),
      sampleDocument({ id: 'f3', fileName: 'notes.txt', fileType: 'PlainText', status: 'Extracting', chunkCount: 0, pageCount: null }),
    ])
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('tab', { name: 'Materials' }))

    const ready = await screen.findByRole('article', { name: 'cell-membrane-uk.pdf' })
    expect(within(ready).getByText('Text ready')).toBeInTheDocument()
    expect(within(ready).getByText('PDF · 2 pages · 34 KB · 8 sections')).toBeInTheDocument()
    const failed = screen.getByRole('article', { name: 'scan.pdf' })
    expect(within(failed).getByRole('alert')).toHaveTextContent('This PDF has no text layer.')
    expect(within(failed).getByRole('button', { name: 'Retry' })).toBeInTheDocument()
    const processing = screen.getByRole('article', { name: 'notes.txt' })
    expect(within(processing).getByText('Extracting text')).toBeInTheDocument()
    expect(within(processing).getByRole('button', { name: 'Delete notes.txt' })).toBeDisabled()
    expect(screen.getByRole('tab', { name: 'Materials' })).toHaveAttribute('aria-selected', 'true')
  })

  it('uploads a chosen file and polls until its text is ready', async () => {
    let polls = 0
    const queued = sampleDocument({ status: 'Uploaded', chunkCount: 0, pageCount: null })
    let uploaded = false
    const fetchMock = api(
      () => {
        if (!uploaded) return []
        polls++
        return [polls < 2 ? queued : sampleDocument()]
      },
      {
        [`POST ${listUrl}`]: () => {
          uploaded = true
          return { status: 202, body: queued }
        },
      },
    )
    const user = userEvent.setup()
    renderApp(materialsPath)

    await screen.findByText('No materials yet')
    await user.upload(screen.getByLabelText('Upload lecture files'), file('cell-membrane-uk.pdf'))

    expect(await screen.findByText('Queued')).toBeInTheDocument()
    const init = calls(fetchMock, 'POST', listUrl)[0][1] ?? {}
    expect(init.body).toBeInstanceOf(FormData)
    expect((init.body as FormData).get('file')).toBeInstanceOf(File)
    expect(new Headers(init.headers).has('Content-Type')).toBe(false)

    expect(await screen.findByText('Text ready', {}, { timeout: 4000 })).toBeInTheDocument()
    expect(polls).toBeGreaterThanOrEqual(2)
  })

  it('checks files in the browser before uploading', async () => {
    const fetchMock = api([])
    const user = userEvent.setup({ applyAccept: false })
    renderApp(materialsPath)

    await screen.findByText('No materials yet')
    await user.upload(screen.getByLabelText('Upload lecture files'), [file('slides.pptx'), file('huge.pdf', 'x', 11 * 1024 * 1024)])

    expect(await screen.findByText('slides.pptx: Unsupported file type. Upload a PDF, DOCX or TXT file.')).toBeInTheDocument()
    expect(screen.getByText('huge.pdf: The file is larger than 10 MB.')).toBeInTheDocument()
    expect(calls(fetchMock, 'POST', listUrl)).toHaveLength(0)
  })

  it('shows the server reason when an upload is refused, and accepts dropped files', async () => {
    const fetchMock = api([], {
      [`POST ${listUrl}`]: { status: 400, body: { title: 'One or more validation errors occurred.', status: 400, errors: { file: ['The file is not a valid PDF document.'] } } },
    })
    renderApp(materialsPath)

    const zone = (await screen.findByText(/Drop lecture files here/)).closest('label')!
    fireEvent.drop(zone, { dataTransfer: { files: [file('fake.pdf')] } })

    expect(await screen.findByText('fake.pdf: The file is not a valid PDF document.')).toBeInTheDocument()
    expect(calls(fetchMock, 'POST', listUrl)).toHaveLength(1)
  })

  it('explains a file over the server limit', async () => {
    api([], { [`POST ${listUrl}`]: { status: 413, body: { title: 'Payload too large', status: 413, detail: 'The file is larger than 10 MB.' } } })
    const user = userEvent.setup()
    renderApp(materialsPath)

    await screen.findByText('No materials yet')
    await user.upload(screen.getByLabelText('Upload lecture files'), file('almost.pdf', 'x', 9 * 1024 * 1024))

    expect(await screen.findByText('almost.pdf: The file is larger than 10 MB.')).toBeInTheDocument()
  })

  it('adds pasted text after checking its length', async () => {
    const fetchMock = api([], {
      [`POST ${listUrl}/text`]: { status: 202, body: sampleDocument({ isPasted: true, fileName: 'Lecture 7', status: 'Uploaded' }) },
    })
    const user = userEvent.setup()
    renderApp(materialsPath)

    await user.click(await screen.findByRole('button', { name: 'Paste text' }))
    await user.type(screen.getByLabelText('Lecture text'), 'Too short')
    await user.click(screen.getByRole('button', { name: 'Add text' }))
    expect(screen.getByText('Paste at least 20 characters of text.')).toBeInTheDocument()
    expect(calls(fetchMock, 'POST', `${listUrl}/text`)).toHaveLength(0)

    await user.type(screen.getByLabelText('Title (optional)'), 'Lecture 7')
    await user.type(screen.getByLabelText('Lecture text'), ' — осмос і дифузія через мембрану.')
    await user.click(screen.getByRole('button', { name: 'Add text' }))

    await waitFor(() => expect(calls(fetchMock, 'POST', `${listUrl}/text`)).toHaveLength(1))
    expect(JSON.parse(String(calls(fetchMock, 'POST', `${listUrl}/text`)[0][1]?.body))).toEqual({
      title: 'Lecture 7',
      text: 'Too short — осмос і дифузія через мембрану.',
    })
    expect(await screen.findByLabelText('Upload lecture files')).toBeInTheDocument()
  })

  it('shows the extracted sections of a document', async () => {
    api([sampleDocument()], {
      [`GET /api/documents/${sampleDocument().id}/chunks`]: {
        body: [{ id: 'k1', order: 0, heading: 'Тема 3 › 3.1 Будова мембрани', text: 'Основу мембрани становить подвійний шар фосфоліпідів.', tokenEstimate: 21 }],
      },
    })
    const user = userEvent.setup()
    renderApp(materialsPath)

    await user.click(await screen.findByRole('button', { name: 'Show text' }))

    const sections = await screen.findByRole('list', { name: 'Extracted sections' })
    expect(within(sections).getByText(/Тема 3 › 3.1 Будова мембрани/)).toBeInTheDocument()
    expect(within(sections).getByText('Основу мембрани становить подвійний шар фосфоліпідів.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Hide text' })).toHaveAttribute('aria-expanded', 'true')
  })

  it('retries a failed document and deletes a material after confirmation', async () => {
    const failed = sampleDocument({ id: 'f2', fileName: 'scan.pdf', status: 'Failed', errorMessage: 'No text layer.', chunkCount: 0 })
    const fetchMock = api([failed], {
      'POST /api/documents/f2/retry': { status: 202, body: { ...failed, status: 'Uploaded', errorMessage: null } },
      'DELETE /api/documents/f2': { status: 204 },
    })
    const user = userEvent.setup()
    renderApp(materialsPath)

    await user.click(await screen.findByRole('button', { name: 'Retry' }))
    await waitFor(() => expect(calls(fetchMock, 'POST', '/api/documents/f2/retry')).toHaveLength(1))

    await user.click(screen.getByRole('button', { name: 'Delete scan.pdf' }))
    const dialog = await screen.findByRole('dialog', { name: 'Delete “scan.pdf”?' })
    await user.click(within(dialog).getByRole('button', { name: 'Delete material' }))

    await waitFor(() => expect(calls(fetchMock, 'DELETE', '/api/documents/f2')).toHaveLength(1))
  })

  it('keeps materials of an archived deck read-only', async () => {
    mockApi({
      'POST /api/auth/refresh': session(),
      [`GET /api/decks/${deckId}`]: { body: sampleDeck({ isArchived: true }) },
      [`GET ${listUrl}`]: { body: [sampleDocument({ status: 'Failed', errorMessage: 'Broken.', chunkCount: 0 })] },
    })
    renderApp(materialsPath)

    expect(await screen.findByText(/Materials of an archived deck are read-only/)).toBeInTheDocument()
    expect(screen.queryByLabelText('Upload lecture files')).not.toBeInTheDocument()
    await screen.findByRole('article', { name: 'cell-membrane-uk.pdf' })
    expect(screen.queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Delete cell-membrane/ })).not.toBeInTheDocument()
  })
})
