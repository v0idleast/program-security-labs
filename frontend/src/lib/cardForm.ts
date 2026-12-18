import { cardLimits, type CardContent, type CardKind } from '../api/cards'
import { parseCloze } from './cloze'
import { compactErrors, type FieldErrors } from './validation'

export const kindLabels: Record<CardKind, string> = { Basic: 'Basic', Cloze: 'Cloze', MultipleChoice: 'Multiple choice' }

export type CardField = 'question' | 'answer' | 'text' | 'options' | 'correctIndex' | 'explanation'

/** Editable state of the card form; every kind's fields are kept so switching kinds loses nothing. */
export interface CardDraft {
  kind: CardKind
  question: string
  answer: string
  text: string
  options: string[]
  correctIndex: number
  explanation: string
}

export function emptyDraft(kind: CardKind = 'Basic'): CardDraft {
  return { kind, question: '', answer: '', text: '', options: ['', ''], correctIndex: 0, explanation: '' }
}

export function draftFromContent(content: CardContent, explanation: string | null): CardDraft {
  const draft = { ...emptyDraft(content.kind), explanation: explanation ?? '' }
  switch (content.kind) {
    case 'Basic':
      return { ...draft, question: content.question, answer: content.answer }
    case 'Cloze':
      return { ...draft, text: content.text }
    case 'MultipleChoice':
      return { ...draft, question: content.question, options: [...content.options], correctIndex: content.correctIndex }
  }
}

export function contentFromDraft(draft: CardDraft): CardContent {
  switch (draft.kind) {
    case 'Basic':
      return { kind: 'Basic', question: draft.question.trim(), answer: draft.answer.trim() }
    case 'Cloze':
      return { kind: 'Cloze', text: draft.text.trim() }
    case 'MultipleChoice':
      return {
        kind: 'MultipleChoice',
        question: draft.question.trim(),
        options: draft.options.map((o) => o.trim()),
        correctIndex: draft.correctIndex,
      }
  }
}

function required(value: string, max: number, empty: string): string | undefined {
  const trimmed = value.trim()
  if (!trimmed) return empty
  if (trimmed.length > max) return `Use at most ${max} characters.`
  return undefined
}

export function validateCard(draft: CardDraft): FieldErrors<CardField> {
  const explanation =
    draft.explanation.trim().length > cardLimits.explanation ? `Use at most ${cardLimits.explanation} characters.` : undefined

  switch (draft.kind) {
    case 'Basic':
      return compactErrors<CardField>({
        question: required(draft.question, cardLimits.question, 'Enter the question.'),
        answer: required(draft.answer, cardLimits.answer, 'Enter the answer.'),
        explanation,
      })
    case 'Cloze': {
      const empty = required(draft.text, cardLimits.clozeText, 'Enter the text with at least one gap.')
      const parsed = parseCloze(draft.text)
      return compactErrors<CardField>({ text: empty ?? (parsed.ok ? undefined : parsed.error), explanation })
    }
    case 'MultipleChoice': {
      const options = draft.options.map((o) => o.trim())
      let optionsError: string | undefined
      if (options.some((o) => !o)) optionsError = 'Fill in every option or remove the empty ones.'
      else if (options.some((o) => o.length > cardLimits.option)) optionsError = `Each option can have at most ${cardLimits.option} characters.`
      else if (new Set(options.map((o) => o.toLowerCase())).size !== options.length) optionsError = 'Options must be different from each other.'
      else if (options.length < cardLimits.minOptions || options.length > cardLimits.maxOptions)
        optionsError = `Give between ${cardLimits.minOptions} and ${cardLimits.maxOptions} options.`
      return compactErrors<CardField>({
        question: required(draft.question, cardLimits.question, 'Enter the question.'),
        options: optionsError,
        correctIndex: draft.correctIndex >= 0 && draft.correctIndex < options.length ? undefined : 'Choose which option is correct.',
        explanation,
      })
    }
  }
}

/** Front and back as they will be shown, or `null` while the content is incomplete. */
export function previewOf(draft: CardDraft): { front: string; back: string } | null {
  switch (draft.kind) {
    case 'Basic':
      return draft.question.trim() || draft.answer.trim() ? { front: draft.question.trim(), back: draft.answer.trim() } : null
    case 'Cloze': {
      const parsed = parseCloze(draft.text)
      return parsed.ok ? { front: parsed.prompt, back: parsed.answer } : null
    }
    case 'MultipleChoice':
      return draft.question.trim() ? { front: draft.question.trim(), back: draft.options[draft.correctIndex]?.trim() ?? '' } : null
  }
}
