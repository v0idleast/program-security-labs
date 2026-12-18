import { useQueryClient } from '@tanstack/react-query'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { cardKeys } from '../../api/cards'
import { ApiError } from '../../api/client'
import { deckKeys } from '../../api/decks'
import { reviewKeys, submitReview, type ReviewQueue } from '../../api/reviews'
import { gradeForKey, schedulerLabels, type SessionResult } from '../../lib/review'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { GradeButtons } from './GradeButtons'
import { ReviewCardView } from './ReviewCardView'
import { SessionComplete } from './SessionComplete'

interface ReviewSessionProps {
  /** Snapshot of the queue taken when the session started; it does not change while studying. */
  queue: ReviewQueue
  backTo: string
  onRestart: () => void
}

/** Ignore shortcuts while typing or when a modifier is held (browser shortcuts). */
function isShortcutTarget(event: KeyboardEvent): boolean {
  if (event.altKey || event.ctrlKey || event.metaKey || event.repeat) return false
  const target = event.target instanceof HTMLElement ? event.target : null
  return !target?.closest('input, textarea, select, [contenteditable="true"]')
}

/**
 * Runs one review session: show the question, reveal the answer (Space/Enter or the button), grade
 * it (keys 1–4 or the buttons), move on. Each grade is sent once: a ref blocks a second submission
 * while one is in flight, and a 409 from the server (already reviewed) just skips the card.
 */
export function ReviewSession({ queue, backTo, onRestart }: ReviewSessionProps) {
  const queryClient = useQueryClient()
  const [index, setIndex] = useState(0)
  const [revealed, setRevealed] = useState(false)
  const [choice, setChoice] = useState<number | null>(null)
  const [results, setResults] = useState<SessionResult[]>([])
  const [error, setError] = useState<string | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const submitting = useRef(false)
  const shownAt = useRef(0)
  const stage = useRef<HTMLDivElement>(null)

  const cards = queue.cards
  const card = cards[index]

  useEffect(() => {
    shownAt.current = performance.now()
  }, [index])

  // The pressed button disappears with every step. The focus goes to what appears instead, so a screen reader reads it out.
  const isFirst = useRef(true)
  useEffect(() => {
    if (isFirst.current) {
      isFirst.current = false
      return
    }
    stage.current?.querySelector<HTMLElement>(revealed ? '[data-focus="answer"]' : '[data-focus="card"]')?.focus({ preventScroll: true })
  }, [index, revealed])

  const reveal = useCallback(() => setRevealed(true), [])

  const advance = useCallback((result: SessionResult, message: string | null) => {
    setResults((r) => [...r, result])
    setIndex((i) => i + 1)
    setRevealed(false)
    setChoice(null)
    setNotice(message)
  }, [])

  const grade = useCallback(
    async (value: number) => {
      if (!card || !revealed || submitting.current) return
      submitting.current = true
      setPending(true)
      setError(null)
      const elapsedMs = Math.round(performance.now() - shownAt.current)
      try {
        await submitReview(card.cardId, value, elapsedMs)
        advance({ cardId: card.cardId, grade: value, elapsedMs }, null)
        // Card states and counts changed; other pages reload them when shown again.
        void queryClient.invalidateQueries({ queryKey: deckKeys.all, refetchType: 'none' })
        void queryClient.invalidateQueries({ queryKey: cardKeys.all, refetchType: 'none' })
        void queryClient.invalidateQueries({ queryKey: reviewKeys.all, refetchType: 'none' })
      } catch (e) {
        if (e instanceof ApiError && (e.status === 409 || e.status === 404)) {
          advance({ cardId: card.cardId, grade: null, elapsedMs: 0 }, `Skipped a card: ${e.message}`)
        } else {
          setError(errorMessage(e, 'Your answer could not be saved. Check your connection and try again.'))
        }
      } finally {
        submitting.current = false
        setPending(false)
      }
    },
    [advance, card, queryClient, revealed],
  )

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (!card || !isShortcutTarget(event)) return
      const onButton = event.target instanceof HTMLElement && event.target.closest('button, a')
      if (!revealed && (event.key === ' ' || event.key === 'Enter') && !onButton) {
        event.preventDefault()
        reveal()
        return
      }
      const value = revealed ? gradeForKey(event.key) : null
      if (value !== null) {
        event.preventDefault()
        void grade(value)
      }
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [card, grade, reveal, revealed])

  if (!card) {
    return <SessionComplete results={results} backTo={backTo} onRestart={onRestart} />
  }

  const remaining = cards.slice(index)
  const newLeft = remaining.filter((c) => c.isNew).length
  const progress = Math.round((index / cards.length) * 100)

  return (
    <div ref={stage} className="mx-auto max-w-2xl space-y-4">
      <div className="space-y-2">
        <div className="flex items-center justify-between gap-3 text-sm">
          <p className="text-slate-600 dark:text-slate-400">
            Card <span className="font-semibold text-slate-900 tabular-nums dark:text-slate-100">{index + 1}</span> of{' '}
            <span className="tabular-nums">{cards.length}</span>
          </p>
          <p className="flex gap-3 text-xs tabular-nums">
            <span className="text-sky-700 dark:text-sky-300" title="New cards left">
              {newLeft} new
            </span>
            <span className="text-violet-700 dark:text-violet-300" title="Reviews left">
              {remaining.length - newLeft} due
            </span>
          </p>
        </div>
        <div
          role="progressbar"
          aria-label="Session progress"
          aria-valuemin={0}
          aria-valuemax={cards.length}
          aria-valuenow={index}
          className="h-1.5 overflow-hidden rounded-full bg-slate-200 dark:bg-slate-800"
        >
          <div className="h-full rounded-full bg-indigo-600 transition-[width] duration-300 dark:bg-indigo-400" style={{ width: `${progress}%` }} />
        </div>
      </div>

      {notice && (
        <p role="status" className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">
          {notice}
        </p>
      )}

      <ReviewCardView
        key={card.cardId}
        card={card}
        revealed={revealed}
        choice={choice}
        onChoose={(option) => {
          setChoice(option)
          reveal()
        }}
      />

      {error && <FormAlert message={error} />}

      <div className="min-h-24">
        {revealed ? (
          <GradeButtons grades={card.grades} disabled={pending} onGrade={(value) => void grade(value)} />
        ) : (
          <button type="button" className={`${buttonClass('primary')} w-full py-3 text-base`} onClick={reveal} aria-keyshortcuts="Space Enter">
            Show answer
            <kbd className="hidden rounded border border-white/40 px-1.5 font-sans text-xs sm:inline">Space</kbd>
          </button>
        )}
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-slate-500 dark:text-slate-400">
        <p>
          Scheduler: {schedulerLabels[queue.scheduler]}
          <span className="hidden sm:inline"> · Space/Enter shows the answer · 1–4 grade it</span>
        </p>
        <Link to={backTo} className="font-medium text-indigo-600 hover:underline dark:text-indigo-400">
          End session
        </Link>
      </div>
    </div>
  )
}
