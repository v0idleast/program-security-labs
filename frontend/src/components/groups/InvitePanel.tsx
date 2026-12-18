import { useState } from 'react'
import { formatJoinCode } from '../../lib/groups'
import { buttonClass, cardSurface } from '../../lib/ui'

/** The owner's join code with copy and replace buttons. */
export function InvitePanel({ joinCode, onReplace }: { joinCode: string; onReplace: () => void }) {
  const [copied, setCopied] = useState<string | null>(null)
  const code = formatJoinCode(joinCode)

  async function copy() {
    try {
      await navigator.clipboard.writeText(code)
      setCopied(code)
    } catch {
      setCopied(null)
    }
  }

  return (
    <section aria-labelledby="invite-title" className={`${cardSurface} flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:justify-between sm:p-5`}>
      <div>
        <h2 id="invite-title" className="font-semibold">
          Invite students
        </h2>
        <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">Anyone with this code can join. Only you can see it.</p>
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <output aria-label="Join code" className="rounded-lg bg-slate-100 px-3 py-1.5 font-mono text-lg font-semibold tracking-widest select-all dark:bg-slate-800">
          {code}
        </output>
        <button type="button" className={buttonClass('secondary', 'sm')} onClick={copy}>
          <span aria-live="polite">{copied === code ? 'Copied' : 'Copy code'}</span>
        </button>
        <button type="button" className={buttonClass('ghost', 'sm')} onClick={onReplace}>
          New code
        </button>
      </div>
    </section>
  )
}
