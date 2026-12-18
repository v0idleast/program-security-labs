import { useQuery } from '@tanstack/react-query'
import { cardKeys, fetchCardSource } from '../../api/cards'
import { Spinner } from '../Spinner'

/** The piece of lecture text a generated card was made from. */
export function CardSource({ cardId }: { cardId: string }) {
  const source = useQuery({ queryKey: cardKeys.source(cardId), queryFn: ({ signal }) => fetchCardSource(cardId, signal) })

  return (
    <section aria-label="Source text" className="min-w-0 rounded-lg bg-slate-50 p-3 text-sm dark:bg-slate-950/60">
      {source.isPending && (
        <p role="status" className="flex items-center gap-2 text-slate-500 dark:text-slate-400">
          <Spinner /> Loading source…
        </p>
      )}
      {source.isError && <p className="text-slate-600 dark:text-slate-400">The source text is not available any more.</p>}
      {source.data && (
        <>
          <p className="text-xs font-semibold break-words text-slate-500 dark:text-slate-400">
            {source.data.documentName} · section {source.data.order + 1}
            {source.data.heading && <span className="block font-medium text-slate-700 dark:text-slate-200">{source.data.heading}</span>}
          </p>
          <p className="mt-1.5 max-h-72 overflow-y-auto break-words whitespace-pre-line text-slate-700 dark:text-slate-300">{source.data.text}</p>
        </>
      )}
    </section>
  )
}
