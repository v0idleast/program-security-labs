import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useNavigate, useParams } from 'react-router'
import { cardKeys, createCard, fetchCard, updateCard } from '../api/cards'
import { ApiError } from '../api/client'
import { deckKeys, fetchDeck } from '../api/decks'
import { CardForm } from '../components/cards/CardForm'
import { ErrorState, LoadingState } from '../components/StatePanels'
import { draftFromContent, emptyDraft } from '../lib/cardForm'
import { NotFoundPage } from './NotFoundPage'

/** Create a card (`/decks/:deckId/cards/new`) or edit one (`/decks/:deckId/cards/:cardId/edit`). */
export function CardEditorPage() {
  const { deckId = '', cardId } = useParams()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const deck = useQuery({ queryKey: deckKeys.detail(deckId), queryFn: ({ signal }) => fetchDeck(deckId, signal) })
  const card = useQuery({
    queryKey: cardKeys.detail(cardId ?? ''),
    queryFn: ({ signal }) => fetchCard(cardId!, signal),
    enabled: cardId !== undefined,
  })

  // Drafts are edited while going through the Drafts tab, so return there.
  const backToDeck = () => navigate(card.data?.status === 'Draft' ? `/decks/${deckId}?tab=drafts` : `/decks/${deckId}`)
  const refresh = () =>
    Promise.all([queryClient.invalidateQueries({ queryKey: deckKeys.all }), queryClient.invalidateQueries({ queryKey: cardKeys.all })])

  const failed = deck.error ?? card.error
  if (failed) {
    if (failed instanceof ApiError && failed.status === 404) return <NotFoundPage />
    return <ErrorState message="Could not load the card editor." onRetry={() => (deck.isError ? deck.refetch() : card.refetch())} />
  }
  const deckData = deck.data
  if (!deckData || (cardId !== undefined && card.isPending)) return <LoadingState label="Loading…" />
  if (card.data && card.data.deckId !== deckId) return <NotFoundPage />

  const editing = card.data
  const blocked = deckData.isArchived
    ? 'This deck is archived. Restore it to add or change cards.'
    : editing?.status === 'Rejected'
      ? 'Rejected cards cannot be edited.'
      : null

  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to={`/decks/${deckId}`} className="text-indigo-600 hover:underline dark:text-indigo-400">
          ← {deckData.title}
        </Link>
      </nav>
      <h1 className="text-2xl font-bold tracking-tight">{editing ? 'Edit card' : 'New card'}</h1>

      {blocked ? (
        <p className="rounded-lg border border-slate-200 bg-slate-100 px-3 py-2.5 text-sm text-slate-700 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
          {blocked}
        </p>
      ) : (
        <CardForm
          key={editing?.id ?? 'new'}
          initial={editing ? draftFromContent(editing.content, editing.explanation) : emptyDraft()}
          kindLocked={editing !== undefined}
          submitLabel={editing ? 'Save changes' : 'Add card'}
          submitAnotherLabel={editing ? undefined : 'Add & write another'}
          onCancel={backToDeck}
          onSubmit={async (content, explanation, another) => {
            if (editing) await updateCard(editing.id, content, explanation)
            else await createCard(deckId, content, explanation)
            await refresh()
            if (!another) backToDeck()
          }}
        />
      )}
    </div>
  )
}
