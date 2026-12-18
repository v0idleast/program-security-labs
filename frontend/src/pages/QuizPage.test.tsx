import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Quiz } from '../api/quizzes'
import { mockApi, session } from '../test/fetchMock'
import { deckId, quizId, sampleCard, sampleDeck, sampleQuestion, sampleQuiz } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

const basic = sampleQuestion()
const cloze = sampleQuestion({ id: 'q-cloze', order: 2, kind: 'Cloze', prompt: '[...] is the capital of [country].', hints: [null, 'country'] })
const choice = sampleQuestion({ id: 'q-choice', order: 3, kind: 'MultipleChoice', prompt: 'Largest planet?', options: ['Mars', 'Jupiter'], hints: [] })

const graded: Quiz = sampleQuiz(
  [
    { ...basic, givenAnswers: ['mitochondrian'], result: { isCorrect: true, correctAnswers: ['Mitochondrion'], explanation: 'It makes ATP.', cardId: 'c1' } },
    { ...cloze, givenAnswers: [], result: { isCorrect: false, correctAnswers: ['Kyiv', 'Ukraine'], explanation: null, cardId: null } },
    { ...choice, givenAnswers: ['1'], result: { isCorrect: true, correctAnswers: ['Jupiter'], explanation: null, cardId: 'c3' } },
  ],
  { status: 'Graded', score: 2, percent: 67, finishedAt: '2026-12-08T10:05:00Z' },
)

const base = { 'POST /api/auth/refresh': session() }
const quizUrl = `GET /api/quizzes/${quizId}`
const submitUrl = `/api/quizzes/${quizId}/submit`
const saves = Object.fromEntries([basic, cloze, choice].map((q) => [`PUT /api/quizzes/${quizId}/answers/${q.id}`, { status: 204 }]))

function bodies(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => u === url && init?.method === method).map(([, init]) => JSON.parse(String(init?.body)) as unknown)
}

describe('QuizPage', () => {
  it('answers every kind of question, saves as it goes and shows the result', async () => {
    const fetchMock = mockApi({ ...base, ...saves, [quizUrl]: { body: sampleQuiz([basic, cloze, choice]) }, [`POST ${submitUrl}`]: { body: graded } })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    expect(await screen.findByText('Powerhouse of the cell?')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()
    expect(screen.getByLabelText('Your answer')).toHaveFocus()
    await user.keyboard('mitochondrian{Enter}')

    expect(await screen.findByText(cloze.prompt)).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Answered questions' })).toHaveAttribute('aria-valuenow', '1')
    await waitFor(() => expect(bodies(fetchMock, 'PUT', `/api/quizzes/${quizId}/answers/q-basic`)).toContainEqual({ values: ['mitochondrian'] }))
    await user.type(screen.getByLabelText('Gap 1'), 'Kyiv')
    await user.type(screen.getByLabelText(/Gap 2/), 'Ukraine')
    await user.click(screen.getByRole('button', { name: 'Next' }))

    await user.click(screen.getByRole('radio', { name: 'Jupiter' }))
    expect(screen.getByText('3 answered')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Finish quiz' }))
    const dialog = screen.getByRole('dialog', { name: 'Submit the quiz?' })
    expect(dialog).toHaveTextContent('All questions are answered')
    await user.click(within(dialog).getByRole('button', { name: 'Submit' }))

    expect(await screen.findByText('67%')).toBeInTheDocument()
    expect(bodies(fetchMock, 'POST', submitUrl)).toEqual([
      {
        answers: [
          { questionId: 'q-basic', values: ['mitochondrian'] },
          { questionId: 'q-cloze', values: ['Kyiv', 'Ukraine'] },
          { questionId: 'q-choice', values: ['1'] },
        ],
      },
    ])
  })

  it('moves freely between questions and keeps the answers', async () => {
    mockApi({ ...base, ...saves, [quizUrl]: { body: sampleQuiz([basic, cloze, choice]) } })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    await user.type(await screen.findByLabelText('Your answer'), 'nucleus')
    await user.click(screen.getByRole('button', { name: 'Question 3, not answered' }))
    expect(screen.getByRole('radio', { name: 'Mars' })).not.toBeChecked()
    await user.click(screen.getByRole('button', { name: 'Question 1, answered' }))
    expect(screen.getByLabelText('Your answer')).toHaveValue('nucleus')
    expect(screen.getByRole('button', { name: 'Question 1, answered' })).toHaveAttribute('aria-current', 'step')
  })

  it('continues an interrupted quiz at the first open question', async () => {
    mockApi({ ...base, [quizUrl]: { body: sampleQuiz([{ ...basic, givenAnswers: ['saved'] }, cloze]) } })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    expect(await screen.findByText(cloze.prompt)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Previous' }))
    expect(screen.getByLabelText('Your answer')).toHaveValue('saved')
  })

  it('warns about unanswered questions and submits only once', async () => {
    const fetchMock = mockApi({ ...base, [quizUrl]: { body: sampleQuiz([basic, cloze, choice]) }, [`POST ${submitUrl}`]: { body: graded } })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    await user.click(await screen.findByRole('button', { name: 'Finish' }))
    expect(screen.getByRole('dialog')).toHaveTextContent('3 questions are not fully answered')
    await user.dblClick(screen.getByRole('button', { name: 'Submit' }))

    await screen.findByText('67%')
    expect(bodies(fetchMock, 'POST', submitUrl)).toHaveLength(1)
  })

  it('keeps the answers when submitting fails', async () => {
    mockApi({ ...base, ...saves, [quizUrl]: { body: sampleQuiz([basic]) }, [`POST ${submitUrl}`]: { status: 500 } })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    await user.type(await screen.findByLabelText('Your answer'), 'x{Enter}')
    await user.click(screen.getByRole('button', { name: 'Submit' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('could not be submitted')
    await user.click(screen.getByRole('button', { name: 'Keep working' }))
    expect(screen.getByLabelText('Your answer')).toHaveValue('x')
  })

  it('shows the stored result when the quiz was already submitted elsewhere', async () => {
    let quiz = sampleQuiz([basic])
    mockApi({
      ...base,
      [quizUrl]: () => ({ body: quiz }),
      [`POST ${submitUrl}`]: () => {
        quiz = graded
        return { status: 409, body: { title: 'Conflict', detail: 'This quiz has already been submitted.' } }
      },
    })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    await user.click(await screen.findByRole('button', { name: 'Finish quiz' }))
    await user.click(screen.getByRole('button', { name: 'Submit' }))
    expect(await screen.findByText('67%')).toBeInTheDocument()
  })

  it('lists each answer with the right one and the explanation', async () => {
    mockApi({ ...base, [quizUrl]: { body: graded } })
    renderApp(`/quizzes/${quizId}`)

    expect(await screen.findByText('2 of 3 correct')).toBeInTheDocument()
    const first = screen.getByRole('article', { name: 'Question 1: correct' })
    expect(first).toHaveTextContent('mitochondrian')
    expect(first).toHaveTextContent('Mitochondrion')
    expect(first).toHaveTextContent('It makes ATP.')
    const second = screen.getByRole('article', { name: 'Question 2: wrong' })
    expect(second).toHaveTextContent('No answer')
    expect(second).toHaveTextContent('Kyiv, Ukraine')
    expect(within(screen.getByRole('article', { name: 'Question 3: correct' })).queryByText('Right answer')).not.toBeInTheDocument()
  })

  it('keeps the verdict of a deleted card without its text, and explains how typed answers are graded', async () => {
    const erased = { ...basic, id: 'q-erased', prompt: '', givenAnswers: [], result: { isCorrect: true, correctAnswers: [], explanation: null, cardId: null } }
    const typed = { ...basic, id: 'q-typed', order: 2, givenAnswers: ['car'], result: { isCorrect: false, correctAnswers: ['automobile'], explanation: null, cardId: 'c2' } }
    mockApi({ ...base, [quizUrl]: { body: sampleQuiz([erased, typed], { status: 'Graded', score: 1, percent: 50, finishedAt: '2026-12-08T10:05:00Z' }) } })
    renderApp(`/quizzes/${quizId}`)

    const deleted = await screen.findByRole('article', { name: 'Question 1: correct' })
    expect(deleted).toHaveTextContent('This card was deleted.')
    expect(within(deleted).queryByText('Your answer')).not.toBeInTheDocument()
    expect(screen.getByText(/synonyms, abbreviations or another word order count as wrong/)).toBeInTheDocument()
  })

  it('shows only the result when the deck was deleted', async () => {
    mockApi({ ...base, [quizUrl]: { body: { ...sampleQuiz([], { status: 'Graded', questionCount: 5, score: 4, percent: 80, finishedAt: '2026-12-08T10:05:00Z' }), deckId: null, deckTitle: null } } })
    renderApp(`/quizzes/${quizId}`)

    expect(await screen.findByText('80%')).toBeInTheDocument()
    expect(screen.getByText(/The deck of this quiz was deleted/)).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Back to deck' })).not.toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: /Statistics/ }).length).toBeGreaterThan(0)
  })

  it('explains an abandoned quiz, a missing one and a failed load', async () => {
    mockApi({ ...base, [quizUrl]: { body: sampleQuiz([basic], { status: 'Abandoned' }) } })
    const { unmount } = renderApp(`/quizzes/${quizId}`)
    expect(await screen.findByText('This quiz was not finished')).toBeInTheDocument()
    unmount()

    mockApi({ ...base, [quizUrl]: { status: 500 } })
    const second = renderApp(`/quizzes/${quizId}`)
    expect(await screen.findByRole('button', { name: 'Try again' })).toBeInTheDocument()
    second.unmount()

    mockApi(base)
    renderApp(`/quizzes/${quizId}`)
    expect(await screen.findByText(/not found/i)).toBeInTheDocument()
  })
})

describe('Quizzes tab', () => {
  const deckUrl = `GET /api/decks/${deckId}`
  const listUrl = `GET /api/decks/${deckId}/quizzes`
  const cards = `GET /api/decks/${deckId}/cards`

  it('starts a quiz with the chosen settings', async () => {
    const fetchMock = mockApi({
      ...base,
      [deckUrl]: { body: sampleDeck() },
      [listUrl]: { body: [] },
      [cards]: { body: [...Array.from({ length: 12 }, (_, i) => sampleCard({ id: `b${i}` })), sampleCard({ id: 'c', kind: 'Cloze' }), sampleCard({ id: 'd', status: 'Draft' })] },
      [`POST /api/decks/${deckId}/quizzes`]: { status: 201, body: sampleQuiz([basic]) },
      [quizUrl]: { body: sampleQuiz([basic]) },
    })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}?tab=quizzes`)

    await user.click(await screen.findByRole('button', { name: 'New quiz' }))
    const count = await screen.findByLabelText('Number of questions')
    expect(count).toHaveValue(10)
    expect(screen.getByRole('checkbox', { name: /Type the answer \(12 cards\)/ })).toBeChecked()
    expect(screen.getByRole('checkbox', { name: /Multiple choice \(0 cards\)/ })).toBeDisabled()

    await user.click(screen.getByRole('checkbox', { name: /Type the answer/ }))
    expect(count).toHaveValue(1)
    await user.click(screen.getByRole('checkbox', { name: /Type the answer/ }))
    await user.clear(count)
    await user.type(count, '99')
    expect(screen.getByText('Enter a number from 1 to 13.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Start quiz' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: '5' }))
    await user.click(screen.getByRole('button', { name: 'Start quiz' }))

    expect(await screen.findByText('Powerhouse of the cell?')).toBeInTheDocument()
    expect(bodies(fetchMock, 'POST', `/api/decks/${deckId}/quizzes`)).toEqual([{ count: 5, kinds: ['Basic', 'Cloze'] }])
  })

  it('shows history and offers to continue an open quiz instead of a new one', async () => {
    const open = sampleQuiz([basic, cloze]).summary
    mockApi({
      ...base,
      [deckUrl]: { body: sampleDeck() },
      [cards]: { body: [] },
      [listUrl]: { body: [{ ...open, id: 'open' }, graded.summary, { ...open, id: 'x', status: 'Abandoned', finishedAt: '2026-12-07T10:00:00Z' }] },
    })
    renderApp(`/decks/${deckId}?tab=quizzes`)

    expect(await screen.findByRole('link', { name: 'Continue' })).toHaveAttribute('href', '/quizzes/open')
    expect(screen.queryByRole('button', { name: 'New quiz' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /2 of 3 correct · 67%/ })).toHaveAttribute('href', `/quizzes/${quizId}`)
    expect(screen.getByText('Not finished')).toBeInTheDocument()
  })

  it('explains why no quiz can be started', async () => {
    const noCards = sampleDeck({ cardCounts: { Draft: 3, New: 0, Learning: 0, Mature: 0, Suspended: 1, Rejected: 0 } })
    mockApi({ ...base, [deckUrl]: { body: noCards }, [cards]: { body: [] }, [listUrl]: { body: [] } })
    renderApp(`/decks/${deckId}?tab=quizzes`)

    expect(await screen.findByText(/A quiz needs accepted cards/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'New quiz' })).not.toBeInTheDocument()
  })

  it('gives up a quiz after confirmation', async () => {
    const fetchMock = mockApi({
      ...base,
      [quizUrl]: { body: sampleQuiz([basic]) },
      [deckUrl]: { body: sampleDeck() },
      [cards]: { body: [] },
      [listUrl]: { body: [] },
      [`POST /api/quizzes/${quizId}/abandon`]: { body: sampleQuiz([], { status: 'Abandoned' }).summary },
    })
    const user = userEvent.setup()
    renderApp(`/quizzes/${quizId}`)

    await user.click(await screen.findByRole('button', { name: 'Give up' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Give up' }))
    expect(await screen.findByText('No quizzes yet')).toBeInTheDocument()
    expect(fetchMock.mock.calls.some(([u]) => u === `/api/quizzes/${quizId}/abandon`)).toBe(true)
  })
})
