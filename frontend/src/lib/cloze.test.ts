import { describe, expect, it } from 'vitest'
import { clozeSegments, nextGapNumber, parseCloze, wrapInGap } from './cloze'

describe('parseCloze', () => {
  it('renders prompt and answer with hints', () => {
    const result = parseCloze('{{c1::Kyiv}} is the capital of {{c2::Ukraine::country}}.')

    expect(result).toEqual({
      ok: true,
      gaps: [
        { number: 1, answer: 'Kyiv', hint: null },
        { number: 2, answer: 'Ukraine', hint: 'country' },
      ],
      prompt: '[...] is the capital of [country].',
      answer: 'Kyiv is the capital of Ukraine.',
    })
  })

  it.each([
    ['No gaps', 'at least one gap'],
    ['Empty {{c1::}}', 'needs an answer'],
    ['Open {{c1::Paris', 'not closed'],
    ['Stray }} {{c1::ok}}', 'not closed'],
    ['Zero {{c0::x}}', 'start at c1'],
  ])('rejects %j', (text, message) => {
    const result = parseCloze(text)
    expect(result.ok).toBe(false)
    expect(!result.ok && result.error).toContain(message)
  })

  it('supports non-Latin text', () => {
    const result = parseCloze('Столиця — {{c1::Київ}}')
    expect(result.ok && result.answer).toBe('Столиця — Київ')
  })
})

describe('wrapInGap', () => {
  it('wraps the selection in the next gap number', () => {
    expect(nextGapNumber('{{c2::a}} {{c1::b}}')).toBe(3)
    expect(wrapInGap('The sky is blue', 11, 15)).toEqual({ text: 'The sky is {{c1::blue}}', caret: 23 })
  })

  it('inserts an empty gap with the caret inside when nothing is selected', () => {
    expect(wrapInGap('x {{c1::a}} ', 12, 12)).toEqual({ text: 'x {{c1::a}} {{c2::}}', caret: 18 })
  })
})

describe('clozeSegments', () => {
  it('splits text around gaps', () => {
    expect(clozeSegments('{{c1::Kyiv}} is in {{c2::Ukraine::country}}.')).toEqual([
      { type: 'gap', gap: { number: 1, answer: 'Kyiv', hint: null } },
      { type: 'text', text: ' is in ' },
      { type: 'gap', gap: { number: 2, answer: 'Ukraine', hint: 'country' } },
      { type: 'text', text: '.' },
    ])
  })

  it('returns invalid text unchanged', () => {
    expect(clozeSegments('no gaps')).toEqual([{ type: 'text', text: 'no gaps' }])
  })
})
