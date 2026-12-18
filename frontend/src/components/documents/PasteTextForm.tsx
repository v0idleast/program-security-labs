import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import { documentKeys, documentLimits, pasteText } from '../../api/documents'
import { validatePastedText } from '../../lib/documents'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { TextAreaField } from '../forms/TextAreaField'
import { TextField } from '../forms/TextField'
import { Spinner } from '../Spinner'

/** Adds lecture text copied from anywhere (slides, a website, notes) as a material of the deck. */
export function PasteTextForm({ deckId, onDone }: { deckId: string; onDone: () => void }) {
  const queryClient = useQueryClient()
  const [title, setTitle] = useState('')
  const [text, setText] = useState('')
  const [fieldError, setFieldError] = useState<string | undefined>()
  const [formError, setFormError] = useState<string | null>(null)

  const save = useMutation({
    mutationFn: () => pasteText(deckId, { title: title.trim() || null, text }),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: documentKeys.list(deckId) })
      onDone()
    },
    onError: (error) => {
      if (error instanceof ApiError && error.status === 400 && error.fieldErrors.text) setFieldError(error.fieldErrors.text)
      else setFormError(errorMessage(error, 'The text could not be added. Please try again.'))
    },
  })

  function submit(event: FormEvent) {
    event.preventDefault()
    setFormError(null)
    const problem = validatePastedText(text)
    setFieldError(problem ?? undefined)
    if (!problem) save.mutate()
  }

  const length = text.trim().length
  return (
    <form onSubmit={submit} className="space-y-4" noValidate>
      {formError && <FormAlert message={formError} />}
      <TextField label="Title (optional)" value={title} maxLength={255} placeholder="Pasted text" onChange={(e) => setTitle(e.target.value)} />
      <TextAreaField
        label="Lecture text"
        rows={8}
        value={text}
        error={fieldError}
        hint={`${length.toLocaleString('en-US')} / ${documentLimits.pasteMax.toLocaleString('en-US')} characters. Headings in Markdown style (# Topic) are kept as sections.`}
        onChange={(e) => setText(e.target.value)}
      />
      <div className="flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
        <button type="button" className={buttonClass('secondary')} onClick={onDone} disabled={save.isPending}>
          Cancel
        </button>
        <button type="submit" className={buttonClass('primary')} disabled={save.isPending}>
          {save.isPending && <Spinner />}
          Add text
        </button>
      </div>
    </form>
  )
}
