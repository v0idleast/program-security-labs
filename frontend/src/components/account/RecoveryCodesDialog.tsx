import { useState } from 'react'
import { buttonClass } from '../../lib/ui'
import { Modal } from '../Modal'

/** Shows recovery codes; the server cannot show them again, so closing needs a confirmation. */
export function RecoveryCodesDialog({ codes, onClose }: { codes: string[]; onClose: () => void }) {
  const [saved, setSaved] = useState(false)
  const [copied, setCopied] = useState<boolean | null>(null)

  async function copy() {
    try {
      await navigator.clipboard.writeText(codes.join('\n'))
      setCopied(true)
    } catch {
      setCopied(false)
    }
  }

  return (
    <Modal
      title="Save your recovery codes"
      description="If you lose your phone, each of these codes lets you sign in once instead of the app. They are shown only now. Keep them away from your password."
      onClose={() => saved && onClose()}
    >
      <ul aria-label="Recovery codes" className="grid grid-cols-2 gap-2 rounded-lg bg-slate-100 p-4 text-center font-mono text-sm dark:bg-slate-800">
        {codes.map((code) => (
          <li key={code}>{code}</li>
        ))}
      </ul>
      <div className="mt-3 flex items-center gap-3">
        <button type="button" className={buttonClass('secondary', 'sm')} onClick={copy}>
          Copy all
        </button>
        <p role="status" className="text-xs text-slate-600 dark:text-slate-400">
          {copied === true && 'Copied.'}
          {copied === false && 'Could not copy. Please write them down.'}
        </p>
      </div>
      <label className="mt-4 flex items-center gap-2 text-sm">
        <input type="checkbox" checked={saved} onChange={(e) => setSaved(e.target.checked)} />I have saved the codes
      </label>
      <div className="mt-4 flex justify-end">
        <button type="button" className={buttonClass('primary')} disabled={!saved} onClick={onClose}>
          Done
        </button>
      </div>
    </Modal>
  )
}
