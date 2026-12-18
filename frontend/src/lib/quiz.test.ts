import { describe, expect, it } from 'vitest'
import { sampleCard, sampleQuestion } from '../test/fixtures'
import { countEligible, givenTexts, isAnswered } from './quiz'

describe('quiz helpers', () => {
  it('counts a question as answered only when every box is filled', () => {
    const cloze = sampleQuestion({ kind: 'Cloze', hints: [null, 'country'] })
    expect(isAnswered(cloze, undefined)).toBe(false)
    expect(isAnswered(cloze, ['Kyiv', ' '])).toBe(false)
    expect(isAnswered(cloze, ['Kyiv', 'Ukraine'])).toBe(true)

    const choice = sampleQuestion({ kind: 'MultipleChoice', hints: [], options: ['a', 'b'] })
    expect(isAnswered(choice, [])).toBe(false)
    expect(isAnswered(choice, ['0'])).toBe(true)
  })

  it('counts only accepted cards that are not suspended', () => {
    const cards = (['New', 'Learning', 'Mature', 'Draft', 'Rejected', 'Suspended'] as const).map((status) => sampleCard({ status }))
    expect(countEligible([...cards, sampleCard({ kind: 'Cloze' })])).toEqual({ Basic: 3, Cloze: 1, MultipleChoice: 0 })
  })

  it('shows the chosen option as text', () => {
    expect(givenTexts(sampleQuestion({ options: ['Mars', 'Jupiter'], givenAnswers: ['1'] }))).toEqual(['Jupiter'])
    expect(givenTexts(sampleQuestion({ givenAnswers: ['1'] }))).toEqual(['1'])
  })
})
