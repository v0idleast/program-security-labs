import { plural } from '../../lib/stats'
import { buttonClass } from '../../lib/ui'

interface PaginationProps {
  page: number
  pageSize: number
  total: number
  /** One thing that is listed, e.g. "account". */
  noun: [one: string, many: string]
  onChange: (page: number) => void
}

export function Pagination({ page, pageSize, total, noun, onChange }: PaginationProps) {
  const pages = Math.max(1, Math.ceil(total / pageSize))
  return (
    <nav aria-label="Pages" className="flex flex-wrap items-center justify-between gap-3 text-sm text-slate-600 dark:text-slate-400">
      <p role="status">
        {plural(total, ...noun)}
        {pages > 1 && ` · page ${page} of ${pages}`}
      </p>
      {(pages > 1 || page > 1) && (
        <div className="flex gap-2">
          <button type="button" className={buttonClass('secondary', 'sm')} disabled={page <= 1} onClick={() => onChange(Math.min(page - 1, pages))}>
            Previous
          </button>
          <button type="button" className={buttonClass('secondary', 'sm')} disabled={page >= pages} onClick={() => onChange(page + 1)}>
            Next
          </button>
        </div>
      )}
    </nav>
  )
}
