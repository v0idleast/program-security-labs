import { useState, type FormEvent } from 'react'
import { ApiError } from '../../api/client'
import type { Deck, SaveDeckRequest } from '../../api/decks'
import { parseTags, validateDeck, type DeckField } from '../../lib/deckForm'
import { buttonClass } from '../../lib/ui'
import type { FieldErrors } from '../../lib/validation'
import { FormAlert } from '../forms/FormAlert'
import { TextField } from '../forms/TextField'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'

interface DeckFormDialogProps {
  /** Deck to edit; omitted when creating. */
  deck?: Deck
  onSubmit: (request: SaveDeckRequest) => Promise<unknown>
  onClose: () => void
}

/** Create or edit a deck's title, subject and tags. Server field errors are shown next to the fields. */
export function DeckFormDialog({ deck, onSubmit, onClose }: DeckFormDialogProps) {
  const [title, setTitle] = useState(deck?.title ?? '')
  const [subject, setSubject] = useState(deck?.subject ?? '')
  const [tags, setTags] = useState(deck?.tags.join(', ') ?? '')
  const [errors, setErrors] = useState<FieldErrors<DeckField>>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [pending, setPending] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const tagList = parseTags(tags)
    const found = validateDeck(title, subject, tagList)
    setErrors(found)
    setFormError(null)
    if (Object.keys(found).length > 0) return

    setPending(true)
    try {
      await onSubmit({ title: title.trim(), subject: subject.trim() || null, tags: tagList })
      onClose()
    } catch (error) {
      setPending(false)
      if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        setErrors(error.fieldErrors as FieldErrors<DeckField>)
      } else {
        setFormError(error instanceof ApiError && error.status < 500 ? error.message : 'Could not save the deck. Please try again.')
      }
    }
  }

  return (
    <Modal
      title={deck ? 'Edit deck' : 'New deck'}
      description={deck ? undefined : 'A deck groups the cards of one course or topic.'}
      onClose={pending ? () => {} : onClose}
    >
      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        {formError && <FormAlert message={formError} />}
        <TextField label="Title" name="title" value={title} onChange={(e) => setTitle(e.target.value)} error={errors.title} autoFocus />
        <TextField
          label="Subject (optional)"
          name="subject"
          value={subject}
          onChange={(e) => setSubject(e.target.value)}
          error={errors.subject}
          placeholder="e.g. Molecular Biology"
        />
        <TextField
          label="Tags (optional)"
          name="tags"
          value={tags}
          onChange={(e) => setTags(e.target.value)}
          error={errors.tags}
          hint="Separate tags with commas, e.g. exam, chapter 3"
        />
        <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={pending}>
            {pending && <Spinner />}
            {deck ? 'Save changes' : 'Create deck'}
          </button>
        </div>
      </form>
    </Modal>
  )
}
