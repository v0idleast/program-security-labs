import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { buttonClass, errorMessage } from '../../lib/ui'
import type { FieldErrors } from '../../lib/validation'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface ConfirmIdentityDialogProps {
  title: string
  description: string
  confirmLabel: string
  danger?: boolean
  onConfirm: (password: string, code: string) => Promise<unknown>
  onClose: () => void
}

/** Asks for both factors before a change of the second one. */
export function ConfirmIdentityDialog({ title, description, confirmLabel, danger, onConfirm, onClose }: ConfirmIdentityDialogProps) {
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [errors, setErrors] = useState<FieldErrors<'password' | 'code'>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    setErrors({ password: password ? undefined : 'Enter your password.', code: code.trim() ? undefined : 'Enter the code.' })
    if (!password || !code.trim()) return
    setPending(true)
    try {
      await onConfirm(password, code.trim())
      onClose()
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fieldErrors).length > 0) setErrors(e.fieldErrors)
      else setFormError(errorMessage(e, 'Something went wrong. Please try again.'))
      setPending(false)
    }
  }

  return (
    <Modal title={title} description={description} onClose={pending ? () => {} : onClose}>
      <form noValidate onSubmit={submit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <TextField label="Password" type="password" autoComplete="current-password" maxLength={128} value={password} onChange={(e) => setPassword(e.target.value)} error={errors.password} autoFocus />
        <TextField label="Code" autoComplete="one-time-code" spellCheck={false} maxLength={40} value={code} onChange={(e) => setCode(e.target.value)} error={errors.code} hint="From your app, or a recovery code." />
        <div className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass(danger ? 'danger' : 'primary')} disabled={pending}>
            {pending && <Spinner />}
            {confirmLabel}
          </button>
        </div>
      </form>
    </Modal>
  )
}
