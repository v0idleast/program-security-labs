import { useState } from 'react'
import { buttonClass, errorMessage } from '../lib/ui'
import { FormAlert } from './forms/FormAlert'
import { Modal } from './Modal'
import { Spinner } from './Spinner'

interface ConfirmDialogProps {
  title: string
  description: string
  confirmLabel: string
  onConfirm: () => Promise<unknown>
  onClose: () => void
}

/** Asks before a destructive action; stays open with the error if the action fails. */
export function ConfirmDialog({ title, description, confirmLabel, onConfirm, onClose }: ConfirmDialogProps) {
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function confirm() {
    setPending(true)
    setError(null)
    try {
      await onConfirm()
      onClose()
    } catch (e) {
      setError(errorMessage(e, 'Something went wrong. Please try again.'))
      setPending(false)
    }
  }

  return (
    <Modal title={title} description={description} onClose={pending ? () => {} : onClose}>
      {error && <FormAlert message={error} />}
      <div className="mt-4 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
          Cancel
        </button>
        <button type="button" className={buttonClass('danger')} onClick={confirm} disabled={pending} autoFocus>
          {pending && <Spinner />}
          {confirmLabel}
        </button>
      </div>
    </Modal>
  )
}
