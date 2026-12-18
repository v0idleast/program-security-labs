import { useCallback, useEffect, useRef, useState } from 'react'
import { saveQuizAnswer } from '../api/quizzes'

const DELAY_MS = 600

export type SaveState = 'idle' | 'saving' | 'saved' | 'failed'

/**
 * Saves answers while the student works, so an interrupted quiz can be continued. Requests run strictly one
 * after another (the newest value of a question wins), so they never race each other or the final submission.
 */
export function useQuizAutosave(quizId: string, onFailed: (error: unknown) => void) {
  const [state, setState] = useState<SaveState>('idle')
  const pending = useRef(new Map<string, string[]>())
  const chain = useRef(Promise.resolve())
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined)
  const onFailedRef = useRef(onFailed)

  useEffect(() => {
    onFailedRef.current = onFailed
  })

  const flush = useCallback(() => {
    clearTimeout(timer.current)
    chain.current = chain.current.then(async () => {
      for (const [questionId, values] of [...pending.current]) {
        // Already saved or replaced by a newer value while an earlier request was running.
        if (pending.current.get(questionId) !== values) continue
        setState('saving')
        try {
          await saveQuizAnswer(quizId, questionId, values)
          if (pending.current.get(questionId) === values) pending.current.delete(questionId)
          setState('saved')
        } catch (error) {
          setState('failed')
          onFailedRef.current(error)
          return
        }
      }
    })
    return chain.current
  }, [quizId])

  const save = useCallback(
    (questionId: string, values: string[]) => {
      pending.current.set(questionId, values)
      clearTimeout(timer.current)
      timer.current = setTimeout(() => void flush(), DELAY_MS)
    },
    [flush],
  )

  /** Drops what is not sent yet and waits for a running request; used before submitting or giving up. */
  const stop = useCallback(() => {
    clearTimeout(timer.current)
    pending.current.clear()
    return chain.current
  }, [])

  // Leaving the page saves what is still waiting.
  useEffect(() => () => void flush(), [flush])

  return { state, save, flush, stop }
}
