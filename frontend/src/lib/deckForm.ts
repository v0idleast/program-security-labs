import { deckLimits } from '../api/decks'
import { compactErrors, type FieldErrors } from './validation'

export type DeckField = 'title' | 'subject' | 'tags'

/** Splits "exam, Cells,  exam" into distinct lower-case tags: ["exam", "cells"]. */
export function parseTags(input: string): string[] {
  const tags: string[] = []
  for (const raw of input.split(',')) {
    const tag = raw.trim().toLowerCase()
    if (tag && !tags.includes(tag)) tags.push(tag)
  }
  return tags
}

export function validateDeck(title: string, subject: string, tags: string[]): FieldErrors<DeckField> {
  return compactErrors<DeckField>({
    title: !title.trim()
      ? 'Give the deck a title.'
      : title.trim().length > deckLimits.title
        ? `Use at most ${deckLimits.title} characters.`
        : undefined,
    subject: subject.trim().length > deckLimits.subject ? `Use at most ${deckLimits.subject} characters.` : undefined,
    tags:
      tags.length > deckLimits.tags
        ? `Use at most ${deckLimits.tags} tags.`
        : tags.some((t) => t.length > deckLimits.tag)
          ? `Each tag can have at most ${deckLimits.tag} characters.`
          : undefined,
  })
}
