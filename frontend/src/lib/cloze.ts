/**
 * Client-side copy of the server's cloze rules (`{{c1::answer}}` or `{{c1::answer::hint}}`), used for
 * the live preview and early validation. The server stays the authority.
 */

export interface ClozeGap {
  number: number
  answer: string
  hint: string | null
}

export type ClozeParseResult = { ok: true; gaps: ClozeGap[]; prompt: string; answer: string } | { ok: false; error: string }

export const GAP_PLACEHOLDER = '[...]'

const GAP = /\{\{c(\d{1,3})::((?:(?!::)[^{}])*)(?:::((?:(?!::)[^{}])*))?\}\}/g

export function parseCloze(text: string): ClozeParseResult {
  const gaps: ClozeGap[] = []
  for (const match of text.matchAll(GAP)) {
    const answer = match[2].trim()
    if (!answer) return { ok: false, error: 'Every gap needs an answer, e.g. {{c1::Paris}}.' }
    const number = Number(match[1])
    if (number < 1) return { ok: false, error: 'Gap numbers start at c1.' }
    const hint = match[3]?.trim() || null
    gaps.push({ number, answer, hint })
  }

  const rest = text.replace(GAP, '')
  if (rest.includes('{{') || rest.includes('}}')) {
    return { ok: false, error: 'A gap is not closed or not written as {{c1::answer}}.' }
  }
  if (gaps.length === 0) return { ok: false, error: 'Add at least one gap, e.g. {{c1::Paris}}.' }

  let i = 0
  const prompt = text.replace(GAP, () => {
    const gap = gaps[i++]
    return gap.hint ? `[${gap.hint}]` : GAP_PLACEHOLDER
  })
  i = 0
  const answer = text.replace(GAP, () => gaps[i++].answer)
  return { ok: true, gaps, prompt, answer }
}

/** Next free gap number in `text` (1 when there is none). */
export function nextGapNumber(text: string): number {
  let max = 0
  for (const match of text.matchAll(GAP)) max = Math.max(max, Number(match[1]))
  return max + 1
}

/** Wraps `text[start, end)` in a new gap; returns the new text and where the caret should go. */
export function wrapInGap(text: string, start: number, end: number): { text: string; caret: number } {
  const selected = text.slice(start, end)
  const opening = `{{c${nextGapNumber(text)}::`
  const wrapped = `${opening}${selected}}}`
  return {
    text: text.slice(0, start) + wrapped + text.slice(end),
    // With a selection the caret goes after the gap; without one it goes inside, ready to type the answer.
    caret: selected ? start + wrapped.length : start + opening.length,
  }
}

export type ClozeSegment = { type: 'text'; text: string } | { type: 'gap'; gap: ClozeGap }

/** Splits cloze text into plain text and gaps, for rendering gaps highlighted. Invalid text → one text segment. */
export function clozeSegments(text: string): ClozeSegment[] {
  const parsed = parseCloze(text)
  if (!parsed.ok) return [{ type: 'text', text }]

  const segments: ClozeSegment[] = []
  let last = 0
  let i = 0
  for (const match of text.matchAll(GAP)) {
    const start = match.index ?? 0
    if (start > last) segments.push({ type: 'text', text: text.slice(last, start) })
    segments.push({ type: 'gap', gap: parsed.gaps[i++] })
    last = start + match[0].length
  }
  if (last < text.length) segments.push({ type: 'text', text: text.slice(last) })
  return segments
}
