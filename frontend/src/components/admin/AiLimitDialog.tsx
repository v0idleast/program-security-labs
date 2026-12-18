import { useState, type FormEvent } from 'react'
import { maxAiQuota, type AdminUser } from '../../api/admin'
import { ApiError } from '../../api/client'
import { parseQuota } from '../../lib/admin'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface AiLimitDialogProps {
  user: AdminUser
  onSubmit: (quota: number | null) => Promise<unknown>
  onClose: () => void
}

/** Sets how many AI cards an account may make per day. */
export function AiLimitDialog({ user, onSubmit, onClose }: AiLimitDialogProps) {
  const [own, setOwn] = useState(user.dailyAiQuota !== null)
  const [value, setValue] = useState(String(user.effectiveAiQuota))
  const [error, setError] = useState<string | undefined>()
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    const quota = own ? parseQuota(value) : null
    setFormError(null)
    setError(typeof quota === 'string' ? quota : undefined)
    if (typeof quota === 'string') return
    setPending(true)
    try {
      await onSubmit(quota)
      onClose()
    } catch (e) {
      setPending(false)
      const fieldError = e instanceof ApiError ? e.fieldErrors.dailyAiQuota : undefined
      if (fieldError) setError(fieldError)
      else setFormError(errorMessage(e, 'The limit could not be saved. Please try again.'))
    }
  }

  const radio = 'flex items-center gap-2 text-sm'
  return (
    <Modal
      title="Daily AI limit"
      description={`How many AI cards ${user.displayName} may generate per day. Beyond the limit, cards are rule-based.`}
      onClose={pending ? () => {} : onClose}
    >
      <form noValidate onSubmit={submit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <fieldset className="space-y-2">
          <legend className="sr-only">Limit</legend>
          <label className={radio}>
            <input type="radio" name="limit" checked={!own} onChange={() => setOwn(false)} />
            Default of the server
          </label>
          <label className={radio}>
            <input type="radio" name="limit" checked={own} onChange={() => setOwn(true)} />
            Own limit
          </label>
        </fieldset>
        {own && (
          <TextField label="AI cards per day" type="number" min={0} max={maxAiQuota} step={1} inputMode="numeric" value={value} error={error} hint="0 = rule-based cards only" onChange={(e) => setValue(e.target.value)} />
        )}
        <div className="flex flex-col-reverse gap-2 pt-1 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={pending}>
            {pending && <Spinner />}
            Save limit
          </button>
        </div>
      </form>
    </Modal>
  )
}
