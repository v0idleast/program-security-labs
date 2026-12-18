import { useEffect, useId, useRef, useState, type ReactNode } from 'react'

interface ModalProps {
  title: string
  description?: string
  onClose: () => void
  children: ReactNode
}

/**
 * Accessible dialog: focus moves inside on open and back on close, Escape and the backdrop close it,
 * Tab stays inside. On phones it becomes a bottom sheet.
 */
export function Modal({ title, description, onClose, children }: ModalProps) {
  const titleId = useId()
  const descriptionId = useId()
  const panelRef = useRef<HTMLDivElement>(null)
  const onCloseRef = useRef(onClose)
  // Read while rendering: when effects run, a field with autoFocus already has the focus.
  const [opener] = useState(() => document.activeElement as HTMLElement | null)

  useEffect(() => {
    onCloseRef.current = onClose
  })

  useEffect(() => {
    const panel = panelRef.current
    const focusable = () =>
      Array.from(panel?.querySelectorAll<HTMLElement>('input, textarea, select, button, summary, [href], [tabindex="0"]') ?? []).filter(
        (el) => !el.hasAttribute('disabled'),
      )
    ;(panel?.querySelector<HTMLElement>('[autofocus]') ?? focusable()[0])?.focus()

    function handleKey(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.stopPropagation()
        onCloseRef.current()
      } else if (event.key === 'Tab') {
        const items = focusable()
        const first = items[0]
        const last = items[items.length - 1]
        if (items.length === 0) {
          event.preventDefault() // everything is disabled while saving: do not wander off to the page behind
        } else if (!panel?.contains(document.activeElement)) {
          event.preventDefault() // the focused button was disabled or removed
          first.focus()
        } else if (event.shiftKey && document.activeElement === first) {
          event.preventDefault()
          last.focus()
        } else if (!event.shiftKey && document.activeElement === last) {
          event.preventDefault()
          first.focus()
        }
      }
    }

    document.addEventListener('keydown', handleKey)
    const { overflow } = document.body.style
    document.body.style.overflow = 'hidden'
    return () => {
      document.removeEventListener('keydown', handleKey)
      document.body.style.overflow = overflow
      // The button that opened the dialog may be gone, e.g. with the card that was deleted.
      if (opener?.isConnected && opener !== document.body) opener.focus()
      else document.querySelector<HTMLElement>('main')?.focus({ preventScroll: true })
    }
  }, [opener])

  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center sm:items-center sm:p-4">
      <div aria-hidden="true" className="absolute inset-0 bg-slate-900/50 backdrop-blur-sm dark:bg-black/60" onClick={() => onClose()} />
      <div
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        aria-describedby={description ? descriptionId : undefined}
        className="relative max-h-[90dvh] w-full overflow-y-auto rounded-t-2xl border border-slate-200 bg-white p-5 shadow-xl sm:max-w-lg sm:rounded-2xl sm:p-6 dark:border-slate-800 dark:bg-slate-900"
      >
        <h2 id={titleId} className="text-lg font-semibold">
          {title}
        </h2>
        {description && (
          <p id={descriptionId} className="mt-1 text-sm text-slate-600 dark:text-slate-400">
            {description}
          </p>
        )}
        <div className="mt-5">{children}</div>
      </div>
    </div>
  )
}
