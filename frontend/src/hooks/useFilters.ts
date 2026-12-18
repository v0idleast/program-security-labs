import { useCallback } from 'react'
import { useSearchParams } from 'react-router'

/** Filters kept in the address, so that a reload or a link keeps them. Changing one returns to the first page. */
export function useFilters() {
  const [params, setParams] = useSearchParams()
  const set = useCallback(
    (key: string, value: string | null) =>
      setParams(
        (old) => {
          const next = new URLSearchParams(old)
          if (value) next.set(key, value)
          else next.delete(key)
          if (key !== 'page') next.delete('page')
          return next
        },
        { replace: true },
      ),
    [setParams],
  )
  const page = Math.max(1, Math.trunc(Number(params.get('page'))) || 1)
  return { get: (key: string) => params.get(key) ?? '', set, page }
}
