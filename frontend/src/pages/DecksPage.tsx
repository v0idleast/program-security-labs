import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { createDeck, deckKeys, fetchDecks, type Deck } from '../api/decks'
import { fetchReviewQueue, reviewKeys } from '../api/reviews'
import { DeckBadges } from '../components/decks/DeckBadges'
import { DeckFormDialog } from '../components/decks/DeckFormDialog'
import { ImportDialog } from '../components/transfer/ImportDialog'
import { EmptyState, ErrorState, LoadingState } from '../components/StatePanels'
import { buttonClass, cardSurface } from '../lib/ui'

const tabs = [
  { archived: false, label: 'Active' },
  { archived: true, label: 'Archived' },
] as const

export function DecksPage() {
  const [archived, setArchived] = useState(false)
  const [search, setSearch] = useState('')
  const [creating, setCreating] = useState(false)
  const [importing, setImporting] = useState(false)
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  const decks = useQuery({ queryKey: deckKeys.list(archived), queryFn: ({ signal }) => fetchDecks(archived, signal) })
  const reviews = useQuery({ queryKey: reviewKeys.queue(null), queryFn: ({ signal }) => fetchReviewQueue(null, signal) })
  const toStudy = reviews.data?.cards.length ?? 0

  const visible = useMemo(() => {
    const term = search.trim().toLowerCase()
    if (!term || !decks.data) return decks.data ?? []
    return decks.data.filter((d) =>
      [d.title, d.subject ?? '', ...d.tags].some((value) => value.toLowerCase().includes(term)),
    )
  }, [decks.data, search])

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Decks</h1>
          <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">Your card collections, one per course or topic.</p>
        </div>
        <div className="flex flex-wrap gap-2">
          {toStudy > 0 && (
            <Link to="/review" className={buttonClass('primary')}>
              Review all
              <span className="rounded-full bg-white/20 px-1.5 text-xs tabular-nums">{toStudy}</span>
            </Link>
          )}
          <button type="button" className={buttonClass('secondary')} onClick={() => setImporting(true)}>
            Import
          </button>
          <button type="button" className={buttonClass(toStudy > 0 ? 'secondary' : 'primary')} onClick={() => setCreating(true)}>
            <svg viewBox="0 0 24 24" className="size-4" fill="none" stroke="currentColor" strokeWidth="2.5" aria-hidden="true">
              <path d="M12 5v14M5 12h14" strokeLinecap="round" />
            </svg>
            New deck
          </button>
        </div>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div role="tablist" aria-label="Deck state" className="inline-flex rounded-lg bg-slate-100 p-1 dark:bg-slate-800/70">
          {tabs.map((tab) => (
            <button
              key={tab.label}
              type="button"
              role="tab"
              aria-selected={archived === tab.archived}
              onClick={() => setArchived(tab.archived)}
              className={`rounded-md px-3 py-1.5 text-sm font-medium transition ${
                archived === tab.archived
                  ? 'bg-white text-slate-900 shadow-sm dark:bg-slate-900 dark:text-slate-100'
                  : 'text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-slate-200'
              }`}
            >
              {tab.label}
            </button>
          ))}
        </div>
        <input
          type="search"
          aria-label="Search decks"
          placeholder="Search by title, subject or tag"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          className="w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm shadow-sm outline-hidden placeholder:text-slate-400 focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 sm:w-72 dark:border-slate-700 dark:bg-slate-900 dark:placeholder:text-slate-500"
        />
      </div>

      {decks.isPending && <LoadingState label="Loading decks…" />}
      {decks.isError && <ErrorState message="Could not load your decks." onRetry={() => decks.refetch()} />}
      {decks.data && decks.data.length === 0 && (
        <EmptyState
          title={archived ? 'No archived decks' : 'No decks yet'}
          text={archived ? 'Decks you archive appear here. They keep their cards and can be restored.' : 'Create your first deck, then add cards to it.'}
          action={
            !archived && (
              <button type="button" className={buttonClass('primary')} onClick={() => setCreating(true)}>
                Create a deck
              </button>
            )
          }
        />
      )}
      {decks.data && decks.data.length > 0 && visible.length === 0 && (
        <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">No decks match “{search.trim()}”.</p>
      )}
      {visible.length > 0 && (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {visible.map((deck) => (
            <li key={deck.id}>
              <DeckTile deck={deck} />
            </li>
          ))}
        </ul>
      )}

      {importing && <ImportDialog onClose={() => setImporting(false)} />}
      {creating && (
        <DeckFormDialog
          onClose={() => setCreating(false)}
          onSubmit={async (request) => {
            const deck = await createDeck(request)
            await queryClient.invalidateQueries({ queryKey: deckKeys.all })
            navigate(`/decks/${deck.id}`)
          }}
        />
      )}
    </div>
  )
}

function DeckTile({ deck }: { deck: Deck }) {
  const drafts = deck.cardCounts.Draft
  return (
    <Link
      to={`/decks/${deck.id}`}
      className={`${cardSurface} group flex h-full flex-col gap-3 p-5 transition hover:border-indigo-300 hover:shadow-md focus-visible:outline-2 focus-visible:outline-indigo-500 dark:hover:border-indigo-500/50`}
    >
      <div className="min-w-0">
        <h2 className="truncate font-semibold group-hover:text-indigo-700 dark:group-hover:text-indigo-300">{deck.title}</h2>
        {deck.subject && <p className="truncate text-sm text-slate-600 dark:text-slate-400">{deck.subject}</p>}
      </div>
      {deck.tags.length > 0 && (
        <ul className="flex flex-wrap gap-1.5" aria-label="Tags">
          {deck.tags.map((tag) => (
            <li key={tag} className="rounded-md bg-slate-100 px-1.5 py-0.5 text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-300">
              #{tag}
            </li>
          ))}
        </ul>
      )}
      <p className="mt-auto flex flex-wrap items-center gap-x-3 gap-y-1 pt-1 text-sm text-slate-500 dark:text-slate-400">
        <span>
          {deck.cardCount} {deck.cardCount === 1 ? 'card' : 'cards'}
        </span>
        {drafts > 0 && (
          <span className="rounded-full bg-amber-100 px-2 py-0.5 text-xs font-medium text-amber-800 dark:bg-amber-500/15 dark:text-amber-300">
            {drafts} to review
          </span>
        )}
        <DeckBadges deck={deck} />
      </p>
    </Link>
  )
}
