import { QRCodeSVG } from 'qrcode.react'
import { useState, type FormEvent } from 'react'
import { enableTwoFactor, setUpTwoFactor, type AuthResponse, type TwoFactorSetup } from '../../api/auth'
import { ApiError } from '../../api/client'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface TwoFactorSetupDialogProps {
  onEnabled: (session: AuthResponse, recoveryCodes: string[]) => void
  onClose: () => void
}

/** Password, then the QR code and the first code from the app. The QR code is drawn here, so the secret goes to no other service. */
export function TwoFactorSetupDialog({ onEnabled, onClose }: TwoFactorSetupDialogProps) {
  const [setup, setSetup] = useState<TwoFactorSetup | null>(null)
  const [value, setValue] = useState('')
  const [error, setError] = useState<string | undefined>()
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    setError(value.trim() ? undefined : setup ? 'Enter the code.' : 'Enter your password.')
    if (!value.trim()) return
    setPending(true)
    try {
      if (setup) {
        const enabled = await enableTwoFactor(value.trim())
        onEnabled(enabled.session, enabled.recoveryCodes)
        return
      }
      setSetup(await setUpTwoFactor(value))
      setValue('')
    } catch (e) {
      const fieldError = e instanceof ApiError ? (e.fieldErrors.code ?? e.fieldErrors.password) : undefined
      if (fieldError) setError(fieldError)
      else setFormError(errorMessage(e, 'Something went wrong. Please try again.'))
    }
    setPending(false)
  }

  return (
    <Modal
      title="Turn on two-factor sign-in"
      description={setup ? 'Scan the picture with an authenticator app, then type the code it shows.' : 'Confirm that it is you.'}
      onClose={pending ? () => {} : onClose}
    >
      <form noValidate onSubmit={submit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        {setup && (
          <div className="flex flex-col items-center gap-3">
            <div className="rounded-lg bg-white p-3">
              <QRCodeSVG value={setup.uri} size={176} title="QR code for the authenticator app" />
            </div>
            <p className="text-center text-sm text-slate-600 dark:text-slate-400">
              Cannot scan it? Type this key into the app:
              <code className="mt-1 block font-mono text-xs break-all text-slate-900 dark:text-slate-100">{setup.secret.match(/.{1,4}/g)?.join(' ')}</code>
            </p>
          </div>
        )}
        {setup ? (
          <TextField key="code" label="Code from the app" inputMode="numeric" autoComplete="one-time-code" maxLength={10} value={value} onChange={(e) => setValue(e.target.value)} error={error} autoFocus />
        ) : (
          <TextField key="password" label="Password" type="password" autoComplete="current-password" maxLength={128} value={value} onChange={(e) => setValue(e.target.value)} error={error} autoFocus />
        )}
        <div className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={pending}>
            {pending && <Spinner />}
            {setup ? 'Turn on' : 'Continue'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
