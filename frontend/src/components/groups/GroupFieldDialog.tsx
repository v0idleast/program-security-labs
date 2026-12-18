import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface GroupFieldDialogProps {
  title: string
  description?: string
  label: string
  /** Name of the field in the API, for its validation errors. */
  field: 'name' | 'code'
  initialValue?: string
  submitLabel: string
  validate: (value: string) => string | undefined
  onSubmit: (value: string) => Promise<unknown>
  onClose: () => void
}

/** Dialog with one text field: create or rename a group, or join one by code. */
export function GroupFieldDialog({ title, description, label, field, initialValue = '', submitLabel, validate, onSubmit, onClose }: GroupFieldDialogProps) {
  const [value, setValue] = useState(initialValue)
  const [error, setError] = useState<string | undefined>()
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const invalid = validate(value)
    setError(invalid)
    setFormError(null)
    if (invalid) return

    setPending(true)
    try {
      await onSubmit(value.trim())
      onClose()
    } catch (e) {
      setPending(false)
      const fieldError = e instanceof ApiError ? e.fieldErrors[field] : undefined
      if (fieldError) setError(fieldError)
      else setFormError(errorMessage(e, 'Something went wrong. Please try again.'))
    }
  }

  return (
    <Modal title={title} description={description} onClose={pending ? () => {} : onClose}>
      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <TextField label={label} name={field} value={value} onChange={(e) => setValue(e.target.value)} error={error} autoComplete="off" autoFocus />
        <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={pending}>
            {pending && <Spinner />}
            {submitLabel}
          </button>
        </div>
      </form>
    </Modal>
  )
}
