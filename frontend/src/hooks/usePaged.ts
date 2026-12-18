import { useState } from 'react'

/** Rows shown at once in long lists; thousands of cards at once make the page slow. */
export const PAGE_SIZE = 50

/** One page of a list that is completely loaded. Stays in range when the list gets shorter. */
export function usePaged<T>(items: readonly T[], pageSize = PAGE_SIZE) {
  const [wanted, setPage] = useState(1)
  const page = Math.min(wanted, Math.max(1, Math.ceil(items.length / pageSize)))
  return { page, setPage, pageSize, total: items.length, shown: items.slice((page - 1) * pageSize, page * pageSize) }
}
