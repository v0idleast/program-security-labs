import { useQuery } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { deckKeys, fetchDecks } from '../../api/decks'
import { plural } from '../../lib/stats'
import { buttonClass, errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { Modal } from '../Modal'
import { Spinner } from '../Spinner'
import { ErrorState, LoadingState } from '../StatePanels'

interface ShareDeckDialogProps {
  groupName: string
  sharedDeckIds: string[]
  onShare: (deckId: string) => Promise<unknown>
  onClose: () => void
}

/** Lets the student pick one of their active decks that is not shared with the group yet. */
export function ShareDeckDialog({ groupName, sharedDeckIds, onShare, onClose }: ShareDeckDialogProps) {
  const decks = useQuery({ queryKey: deckKeys.list(false), queryFn: ({ signal }) => fetchDecks(false, signal) })
  const [selected, setSelected] = useState<string | null>(null)
  const [pending, setPending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const choices = decks.data?.filter((d) => !sharedDeckIds.includes(d.id)) ?? []

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!selected) return
    setPending(true)
    setError(null)
    try {
      await onShare(selected)
      onClose()
    } catch (e) {
      setPending(false)
      setError(errorMessage(e, 'The deck could not be shared. Please try again.'))
    }
  }

  return (
    <Modal
      title={`Share a deck with “${groupName}”`}
      description="Members see its accepted cards and can keep their own copies, also after you stop sharing. Drafts, study materials and your progress stay private."
      onClose={pending ? () => {} : onClose}
    >
      <form onSubmit={handleSubmit} className="space-y-4">
        {error && <FormAlert message={error} />}
        {decks.isPending && <LoadingState label="Loading decks…" />}
        {decks.isError && <ErrorState message="Could not load your decks." onRetry={() => decks.refetch()} />}
        {decks.data && choices.length === 0 && (
          <p className="text-sm text-slate-600 dark:text-slate-400">
            {decks.data.length === 0 ? 'You have no active decks yet.' : 'All your active decks are already shared with this group.'}
          </p>
        )}
        {choices.length > 0 && (
          <fieldset className="max-h-72 space-y-2 overflow-y-auto p-0.5">
            <legend className="sr-only">Deck to share</legend>
            {choices.map((deck) => (
              <label
                key={deck.id}
                className="flex cursor-pointer items-center gap-3 rounded-lg border border-slate-200 px-3 py-2.5 text-sm has-checked:border-indigo-500 has-checked:bg-indigo-50 dark:border-slate-700 dark:has-checked:border-indigo-400 dark:has-checked:bg-indigo-500/10"
              >
                <input type="radio" name="deck" value={deck.id} checked={selected === deck.id} onChange={() => setSelected(deck.id)} className="accent-indigo-600" />
                <span className="min-w-0 flex-1 truncate font-medium">{deck.title}</span>
                <span className="shrink-0 text-slate-500 dark:text-slate-400">{plural(deck.cardCount - deck.cardCounts.Draft, 'card')}</span>
              </label>
            ))}
          </fieldset>
        )}
        <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
          <button type="button" className={buttonClass('secondary')} onClick={onClose} disabled={pending}>
            Cancel
          </button>
          <button type="submit" className={buttonClass('primary')} disabled={pending || !selected}>
            {pending && <Spinner />}
            Share deck
          </button>
        </div>
      </form>
    </Modal>
  )
}
