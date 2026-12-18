import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type KeyboardEvent } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router'
import { cardKeys, changeCardStatus, deleteCard, fetchCards, type Card, type CardAction } from '../api/cards'
import { ApiError } from '../api/client'
import { fetchReviewQueue, reviewKeys } from '../api/reviews'
import { cardStatuses, deckKeys, deleteDeck, fetchDeck, setDeckArchived, updateDeck, type CardStatus, type Deck } from '../api/decks'
import { Pagination } from '../components/admin/Pagination'
import { DraftsPanel } from '../components/cards/DraftsPanel'
import { CardListItem } from '../components/cards/CardListItem'
import { ConfirmDialog } from '../components/ConfirmDialog'
import { MaterialsPanel } from '../components/documents/MaterialsPanel'
import { DeckBadges } from '../components/decks/DeckBadges'
import { DeckFormDialog } from '../components/decks/DeckFormDialog'
import { FormAlert } from '../components/forms/FormAlert'
import { QuizzesPanel } from '../components/quiz/QuizzesPanel'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { DeckFilesDialog } from '../components/transfer/DeckFilesDialog'
import { ImportDialog } from '../components/transfer/ImportDialog'
import { usePaged } from '../hooks/usePaged'
import { buttonClass, cardSurface, errorMessage } from '../lib/ui'
import { NotFoundPage } from './NotFoundPage'

type Dialog = { type: 'edit' } | { type: 'files' } | { type: 'import' } | { type: 'delete-deck' } | { type: 'delete-card'; card: Card } | null
type Tab = 'cards' | 'materials' | 'drafts' | 'quizzes'

const tabs: { id: Tab; label: string }[] = [
  { id: 'cards', label: 'Cards' },
  { id: 'materials', label: 'Materials' },
  { id: 'drafts', label: 'Drafts' },
  { id: 'quizzes', label: 'Quizzes' },
]

export function DeckPage() {
  const { deckId = '' } = useParams()
  const deck = useQuery({ queryKey: deckKeys.detail(deckId), queryFn: ({ signal }) => fetchDeck(deckId, signal) })

  if (deck.isPending) return <LoadingState label="Loading deck…" />
  if (deck.isError) {
    if (deck.error instanceof ApiError && deck.error.status === 404) return <NotFoundPage />
    return <ErrorState message="Could not load this deck." onRetry={() => deck.refetch()} />
  }
  return <DeckView deck={deck.data} />
}

function DeckView({ deck }: { deck: Deck }) {
  const queryClient = useQueryClient()
  const navigate = useNavigate()
  const [status, setStatus] = useState<CardStatus | null>(null)
  const [dialog, setDialog] = useState<Dialog>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [params, setParams] = useSearchParams()
  const tab: Tab = tabs.find((t) => t.id === params.get('tab'))?.id ?? 'cards'
  const openTab = (id: Tab) => setParams(id === 'cards' ? {} : { tab: id }, { replace: true })

  // Arrow keys move between tabs, as in every tab list; Tab goes on to the content.
  const moveTab = (event: KeyboardEvent, from: Tab) => {
    const at = tabs.findIndex((t) => t.id === from)
    const to = { ArrowRight: at + 1, ArrowLeft: at - 1, Home: 0, End: tabs.length - 1 }[event.key]
    if (to === undefined) return
    event.preventDefault()
    const target = tabs[(to + tabs.length) % tabs.length].id
    openTab(target)
    document.getElementById(`tab-${target}`)?.focus()
  }

  const cards = useQuery({ queryKey: cardKeys.list(deck.id, status), queryFn: ({ signal }) => fetchCards(deck.id, status, signal) })
  const reviews = useQuery({
    queryKey: reviewKeys.queue(deck.id),
    queryFn: ({ signal }) => fetchReviewQueue(deck.id, signal),
    enabled: !deck.isArchived,
  })
  const paged = usePaged(cards.data ?? [])
  const toStudy = reviews.data?.cards.length ?? 0

  const refresh = () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: deckKeys.all }),
      queryClient.invalidateQueries({ queryKey: cardKeys.all }),
      queryClient.invalidateQueries({ queryKey: reviewKeys.all }),
    ])

  const run = useMutation({
    mutationFn: (job: () => Promise<unknown>) => job(),
    onMutate: () => setActionError(null),
    onSuccess: refresh,
    onError: (error) => setActionError(errorMessage(error, 'The change could not be saved. Please try again.')),
  })

  const cardAction = (card: Card, action: CardAction) => run.mutate(() => changeCardStatus(card.id, action))
  const filters: (CardStatus | null)[] = [null, ...cardStatuses]

  return (
    <div className="space-y-6">
      <nav aria-label="Breadcrumb" className="text-sm">
        <Link to="/decks" className="text-indigo-600 hover:underline dark:text-indigo-400">
          ← All decks
        </Link>
      </nav>

      <header className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 space-y-2">
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-2xl font-bold tracking-tight break-words">{deck.title}</h1>
            {deck.isArchived && (
              <span className="rounded-full bg-slate-200 px-2 py-0.5 text-xs font-medium text-slate-700 dark:bg-slate-700 dark:text-slate-200">
                Archived
              </span>
            )}
            <DeckBadges deck={deck} />
          </div>
          {deck.subject && <p className="text-slate-600 dark:text-slate-400">{deck.subject}</p>}
          {deck.tags.length > 0 && (
            <ul className="flex flex-wrap gap-1.5" aria-label="Tags">
              {deck.tags.map((tag) => (
                <li key={tag} className="rounded-md bg-slate-100 px-1.5 py-0.5 text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                  #{tag}
                </li>
              ))}
            </ul>
          )}
        </div>
        <div className="flex shrink-0 flex-wrap gap-2">
          {!deck.isArchived && (
            <>
              {reviews.isSuccess &&
                (toStudy > 0 ? (
                  <Link to={`/review?deck=${deck.id}`} className={buttonClass('primary')}>
                    Study now
                    <span className="rounded-full bg-white/20 px-1.5 text-xs tabular-nums">{toStudy}</span>
                  </Link>
                ) : (
                  <span className="inline-flex items-center px-2 text-sm text-slate-500 dark:text-slate-400">Nothing to study now</span>
                ))}
              <Link to={`/decks/${deck.id}/cards/new`} className={buttonClass(reviews.isSuccess && toStudy > 0 ? 'secondary' : 'primary')}>
                Add card
              </Link>
              <button type="button" className={buttonClass('secondary')} onClick={() => setDialog({ type: 'edit' })}>
                Edit
              </button>
            </>
          )}
          <button type="button" className={buttonClass('secondary')} onClick={() => setDialog({ type: 'files' })}>
            Import / export
          </button>
          <button
            type="button"
            className={buttonClass('secondary')}
            disabled={run.isPending}
            onClick={() => run.mutate(() => setDeckArchived(deck.id, !deck.isArchived))}
          >
            {deck.isArchived ? 'Restore' : 'Archive'}
          </button>
          <button
            type="button"
            className={buttonClass('dangerGhost')}
            onClick={() => setDialog({ type: 'delete-deck' })}
          >
            Delete
          </button>
        </div>
      </header>

      {deck.isArchived && (
        <p className="rounded-lg border border-slate-200 bg-slate-100 px-3 py-2.5 text-sm text-slate-700 dark:border-slate-700 dark:bg-slate-800/60 dark:text-slate-300">
          This deck is archived and read-only. Restore it to add or change cards.
          {deck.sharedGroupCount > 0 && ' Until then, study groups cannot see it.'}
        </p>
      )}
      {actionError && <FormAlert message={actionError} />}

      <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        {[
          { label: 'Cards', value: deck.cardCount },
          { label: 'New', value: deck.cardCounts.New },
          { label: 'In review', value: deck.cardCounts.Learning + deck.cardCounts.Mature },
          { label: 'Drafts', value: deck.cardCounts.Draft },
        ].map((stat) => (
          <div key={stat.label} className={`${cardSurface} px-4 py-3`}>
            <dt className="text-xs text-slate-500 dark:text-slate-400">{stat.label}</dt>
            <dd className="text-xl font-semibold tabular-nums">{stat.value}</dd>
          </div>
        ))}
      </dl>

      <div role="tablist" aria-label="Deck sections" className="flex gap-1 overflow-x-auto overflow-y-hidden border-b border-slate-200 dark:border-slate-800">
        {tabs.map((t) => (
          <button
            key={t.id}
            id={`tab-${t.id}`}
            type="button"
            role="tab"
            aria-selected={tab === t.id}
            aria-controls={tab === t.id ? `tab-panel-${t.id}` : undefined}
            tabIndex={tab === t.id ? 0 : -1}
            onKeyDown={(event) => moveTab(event, t.id)}
            onClick={() => openTab(t.id)}
            className={`-mb-px border-b-2 px-3 py-2 text-sm font-medium transition ${
              tab === t.id
                ? 'border-indigo-600 text-indigo-700 dark:border-indigo-400 dark:text-indigo-300'
                : 'border-transparent text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-slate-100'
            }`}
          >
            {t.label}
            {t.id === 'drafts' && deck.cardCounts.Draft > 0 && (
              <span className="ml-1.5 rounded-full bg-amber-100 px-1.5 text-xs tabular-nums text-amber-800 dark:bg-amber-500/15 dark:text-amber-300">{deck.cardCounts.Draft}</span>
            )}
          </button>
        ))}
      </div>

      {tab === 'materials' ? (
        <div id="tab-panel-materials" role="tabpanel" aria-labelledby="tab-materials">
          <MaterialsPanel deck={deck} />
        </div>
      ) : tab === 'quizzes' ? (
        <div id="tab-panel-quizzes" role="tabpanel" aria-labelledby="tab-quizzes">
          <QuizzesPanel deck={deck} />
        </div>
      ) : tab === 'drafts' ? (
        <div id="tab-panel-drafts" role="tabpanel" aria-labelledby="tab-drafts">
          <DraftsPanel
            deck={deck}
            busy={run.isPending}
            run={(job) => run.mutate(job)}
            onAction={cardAction}
            onDelete={(card) => setDialog({ type: 'delete-card', card })}
            onOpenMaterials={() => openTab('materials')}
          />
        </div>
      ) : (
        <section id="tab-panel-cards" role="tabpanel" aria-labelledby="tab-cards" className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div role="group" aria-label="Filter by status" className="-mx-1 flex gap-1.5 overflow-x-auto px-1 pb-1">
              {filters.map((value) => {
                const count = value ? deck.cardCounts[value] : deck.cardCount
                const selected = status === value
                return (
                  <button
                    key={value ?? 'all'}
                    type="button"
                    aria-pressed={selected}
                    onClick={() => {
                      setStatus(value)
                      paged.setPage(1)
                    }}
                    className={`shrink-0 rounded-full border px-3 py-1 text-sm font-medium transition ${
                      selected
                        ? 'border-indigo-600 bg-indigo-600 text-white dark:border-indigo-500 dark:bg-indigo-500'
                        : 'border-slate-300 text-slate-600 hover:bg-slate-100 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800'
                    }`}
                  >
                    {value ?? 'All'} <span className="tabular-nums">{count}</span>
                  </button>
                )
              })}
            </div>
            {!deck.isArchived && deck.cardCounts.Draft > 0 && (
              <button type="button" className={buttonClass('secondary', 'sm')} onClick={() => openTab('drafts')}>
                Review {deck.cardCounts.Draft} {deck.cardCounts.Draft === 1 ? 'draft' : 'drafts'}
              </button>
            )}
          </div>

          {cards.isPending && <LoadingState label="Loading cards…" />}
          {cards.isError && <ErrorState message="Could not load the cards." onRetry={() => cards.refetch()} />}
          {cards.data?.length === 0 &&
            (status ? (
              <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">No cards with status {status}.</p>
            ) : (
              <EmptyState
                title="No cards yet"
                text="Write your first card: a question and answer, a fill-the-gap sentence or a multiple-choice question."
                action={
                  !deck.isArchived && (
                    <Link to={`/decks/${deck.id}/cards/new`} className={buttonClass('primary')}>
                      Add card
                    </Link>
                  )
                }
              />
            ))}
          {cards.data && cards.data.length > 0 && (
            <ul className="space-y-3" aria-label="Cards">
              {paged.shown.map((card) => (
                <li key={card.id}>
                  <CardListItem
                    card={card}
                    readOnly={deck.isArchived}
                    busy={run.isPending}
                    onAction={(action) => cardAction(card, action)}
                    onDelete={() => setDialog({ type: 'delete-card', card })}
                  />
                </li>
              ))}
            </ul>
          )}
          {paged.total > paged.pageSize && (
            <Pagination page={paged.page} pageSize={paged.pageSize} total={paged.total} noun={['card', 'cards']} onChange={paged.setPage} />
          )}
        </section>
      )}

      {dialog?.type === 'edit' && (
        <DeckFormDialog
          deck={deck}
          onClose={() => setDialog(null)}
          onSubmit={async (request) => {
            await updateDeck(deck.id, request)
            await refresh()
          }}
        />
      )}
      {dialog?.type === 'files' && <DeckFilesDialog deck={deck} onImport={() => setDialog({ type: 'import' })} onClose={() => setDialog(null)} />}
      {dialog?.type === 'import' && <ImportDialog deck={deck} onClose={() => setDialog(null)} />}
      {dialog?.type === 'delete-deck' && (
        <ConfirmDialog
          title={`Delete “${deck.title}”?`}
          description={`The deck and its ${deck.cardCount} ${deck.cardCount === 1 ? 'card' : 'cards'}, with materials and quiz questions, will be deleted permanently. Your statistics keep only the numbers: reviews and quiz scores.${deck.sharedGroupCount > 0 ? ' Study groups lose access; copies members made stay.' : ''} Archive it instead if you may need it later.`}
          confirmLabel="Delete deck"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await deleteDeck(deck.id)
            queryClient.removeQueries({ queryKey: deckKeys.detail(deck.id) })
            await queryClient.invalidateQueries({ queryKey: deckKeys.all })
            navigate('/decks', { replace: true })
          }}
        />
      )}
      {dialog?.type === 'delete-card' && (
        <ConfirmDialog
          title="Delete this card?"
          description={`“${dialog.card.front}” will be deleted permanently, also from finished quizzes. Your statistics stay.`}
          confirmLabel="Delete card"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await deleteCard(dialog.card.id)
            await refresh()
          }}
        />
      )}
    </div>
  )
}
