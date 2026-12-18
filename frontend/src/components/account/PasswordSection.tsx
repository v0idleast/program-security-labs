import { useState, type FormEvent } from 'react'
import { changePassword } from '../../api/auth'
import { ApiError } from '../../api/client'
import { useAuth } from '../../hooks/useAuth'
import { buttonClass, cardSurface, errorMessage } from '../../lib/ui'
import { compactErrors, validateNewPassword, type FieldErrors } from '../../lib/validation'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Spinner } from '../Spinner'

type Field = 'currentPassword' | 'newPassword' | 'repeated'
const empty: Record<Field, string> = { currentPassword: '', newPassword: '', repeated: '' }

export function PasswordSection() {
  const { user, continueWith } = useAuth()
  const [form, setForm] = useState(empty)
  const [errors, setErrors] = useState<FieldErrors<Field>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [done, setDone] = useState(false)
  const [pending, setPending] = useState(false)

  const update = (field: Field) => (event: { target: { value: string } }) => setForm((f) => ({ ...f, [field]: event.target.value }))

  async function submit(event: FormEvent) {
    event.preventDefault()
    const found = compactErrors<Field>({
      currentPassword: form.currentPassword ? undefined : 'Enter your present password.',
      newPassword: validateNewPassword(form.newPassword),
      repeated: form.repeated === form.newPassword ? undefined : 'Passwords do not match.',
    })
    setErrors(found)
    setFormError(null)
    setDone(false)
    if (Object.keys(found).length > 0) return

    setPending(true)
    try {
      continueWith(await changePassword(form.currentPassword, form.newPassword))
      setForm(empty)
      setDone(true)
    } catch (e) {
      if (e instanceof ApiError && Object.keys(e.fieldErrors).length > 0) setErrors(e.fieldErrors)
      else setFormError(errorMessage(e, 'The password could not be changed. Please try again.'))
    } finally {
      setPending(false)
    }
  }

  return (
    <section aria-labelledby="password-title" className={`${cardSurface} space-y-4 p-5`}>
      <div>
        <h2 id="password-title" className="font-semibold">
          Password
        </h2>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">Changing it signs you out on all other devices.</p>
      </div>
      <form noValidate onSubmit={submit} className="max-w-sm space-y-4">
        {formError && <FormAlert message={formError} />}
        <input type="hidden" name="username" autoComplete="username" value={user?.email ?? ''} readOnly />
        <TextField label="Present password" type="password" autoComplete="current-password" maxLength={128} value={form.currentPassword} onChange={update('currentPassword')} error={errors.currentPassword} />
        <TextField label="New password" type="password" autoComplete="new-password" maxLength={128} value={form.newPassword} onChange={update('newPassword')} error={errors.newPassword} hint="At least 8 characters, with a letter and a digit." />
        <TextField label="Repeat new password" type="password" autoComplete="new-password" maxLength={128} value={form.repeated} onChange={update('repeated')} error={errors.repeated} />
        <button type="submit" className={buttonClass('primary')} disabled={pending}>
          {pending && <Spinner />}
          Change password
        </button>
        <p role="status" className="text-sm text-emerald-700 dark:text-emerald-400">
          {done && 'Password changed. All other devices were signed out.'}
        </p>
      </form>
    </section>
  )
}
