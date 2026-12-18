import type { Card, CardKind } from '../api/cards'
import type { QuizQuestion } from '../api/quizzes'

export type Answers = Record<string, string[]>

/** How each card kind is asked in a quiz. */
export const questionLabels: Record<CardKind, string> = { Basic: 'Type the answer', Cloze: 'Fill the gaps', MultipleChoice: 'Multiple choice' }

/** A question counts as answered when every box is filled (or an option chosen). */
export function isAnswered(question: QuizQuestion, values: string[] | undefined): boolean {
  const needed = Math.max(1, question.hints.length)
  return values !== undefined && values.length === needed && values.every((v) => v.trim() !== '')
}

/** Cards that can be asked, per kind: accepted and not suspended. */
export function countEligible(cards: Pick<Card, 'kind' | 'status'>[]): Record<CardKind, number> {
  const counts: Record<CardKind, number> = { Basic: 0, Cloze: 0, MultipleChoice: 0 }
  for (const card of cards) {
    if (card.status === 'New' || card.status === 'Learning' || card.status === 'Mature') counts[card.kind]++
  }
  return counts
}

/** The student's answer as text, one entry per expected value; option numbers become the option's text. */
export function givenTexts(question: QuizQuestion): string[] {
  return question.options.length > 0 ? question.givenAnswers.map((v) => question.options[Number(v)] ?? '') : question.givenAnswers
}

export function scoreMessage(percent: number): string {
  if (percent === 100) return 'Perfect score!'
  if (percent >= 80) return 'Great result.'
  if (percent >= 50) return 'Good start. Look at the mistakes below.'
  return 'Keep practising. The right answers are below.'
}

export function formatDateTime(iso: string | null): string {
  return iso ? new Date(iso).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' }) : ''
}

/** How typed answers are graded. Fixed rules, no AI: they cannot know that two different words mean the same. */
export const typedAnswerRules =
  'Typed answers are compared by spelling: small typing mistakes are accepted, but synonyms, abbreviations or another word order count as wrong.'
