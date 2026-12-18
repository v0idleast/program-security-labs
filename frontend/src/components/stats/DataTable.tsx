import type { ReactNode } from 'react'

interface DataTableProps {
  caption: string
  head: string[]
  rows: { key: string; cells: ReactNode[] }[]
}

/** Plain table: first column is the row header, the others are numbers. Scrolls sideways on narrow screens. */
export function DataTable({ caption, head, rows }: DataTableProps) {
  return (
    <div className="overflow-x-auto" tabIndex={0} role="region" aria-label={`Table: ${caption}`}>
      <table className="w-full text-sm">
        <caption className="sr-only">{caption}</caption>
        <thead>
          <tr className="border-b border-slate-200 text-xs text-slate-500 dark:border-slate-800 dark:text-slate-400">
            {head.map((label, i) => (
              <th key={label} scope="col" className={`px-2 py-2 font-medium whitespace-nowrap ${i === 0 ? 'text-left' : 'text-right'}`}>
                {label}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
          {rows.map((row) => (
            <tr key={row.key}>
              {row.cells.map((cell, i) =>
                i === 0 ? (
                  <th key={head[i]} scope="row" className="min-w-32 px-2 py-2 text-left font-normal break-words">
                    {cell}
                  </th>
                ) : (
                  <td key={head[i]} className="px-2 py-2 text-right whitespace-nowrap tabular-nums">
                    {cell}
                  </td>
                ),
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/** The numbers behind a chart, folded away. */
export function ChartNumbers({ children }: { children: ReactNode }) {
  return (
    <details className="text-sm">
      <summary className="cursor-pointer text-indigo-600 hover:underline dark:text-indigo-400">Show numbers</summary>
      <div className="mt-2 max-h-72 overflow-y-auto">{children}</div>
    </details>
  )
}
