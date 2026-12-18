import { describe, expect, it } from 'vitest'
import type { CardContent } from '../api/cards'
import { contentFromDraft, draftFromContent, emptyDraft, previewOf, validateCard } from './cardForm'
import { parseTags, validateDeck } from './deckForm'

describe('card form', () => {
  it('requires question and answer for basic cards', () => {
    expect(validateCard(emptyDraft('Basic'))).toEqual({ question: 'Enter the question.', answer: 'Enter the answer.' })
  })

  it('reports cloze syntax errors on the text field', () => {
    expect(validateCard({ ...emptyDraft('Cloze'), text: 'no gaps' }).text).toContain('at least one gap')
    expect(validateCard({ ...emptyDraft('Cloze'), text: '{{c1::ok}}' })).toEqual({})
  })

  it('checks multiple-choice options', () => {
    const draft = { ...emptyDraft('MultipleChoice'), question: 'Q', options: ['a', 'A'] }
    expect(validateCard(draft).options).toBe('Options must be different from each other.')
    expect(validateCard({ ...draft, options: ['a', ''] }).options).toContain('Fill in every option')
    expect(validateCard({ ...draft, options: ['a', 'b'], correctIndex: 1 })).toEqual({})
  })

  it('round-trips content and trims it', () => {
    const content: CardContent = { kind: 'MultipleChoice', question: 'Q', options: ['x', 'y'], correctIndex: 1 }
    expect(contentFromDraft(draftFromContent(content, 'why'))).toEqual(content)
    expect(contentFromDraft({ ...emptyDraft('Basic'), question: ' Q ', answer: ' A ' })).toEqual({ kind: 'Basic', question: 'Q', answer: 'A' })
  })

  it('previews cloze cards only when valid', () => {
    expect(previewOf({ ...emptyDraft('Cloze'), text: '{{c1::H2O}} is water' })).toEqual({ front: '[...] is water', back: 'H2O is water' })
    expect(previewOf({ ...emptyDraft('Cloze'), text: '{{c1::' })).toBeNull()
  })
})

describe('deck form', () => {
  it('parses distinct lower-case tags', () => {
    expect(parseTags(' Exam, cells,, exam ')).toEqual(['exam', 'cells'])
  })

  it('validates title and tag limits', () => {
    expect(validateDeck('  ', '', [])).toEqual({ title: 'Give the deck a title.' })
    expect(validateDeck('T', '', Array.from({ length: 11 }, (_, i) => `t${i}`)).tags).toBe('Use at most 10 tags.')
  })
})
