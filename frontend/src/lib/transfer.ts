import { importLimits, type ImportResult } from '../api/transfer'
import { plural } from './stats'

/** Quick check before a file is sent; the server checks again. */
export function validateImportFile(file: Pick<File, 'name' | 'size'>): string | null {
  if (!/\.(json|csv)$/i.test(file.name)) return 'Choose a .json or .csv file.'
  if (file.size === 0) return 'The file is empty.'
  if (file.size > importLimits.maxBytes) return 'The file is larger than 5 MB.'
  return null
}

/** Why records were left out, e.g. "2 duplicates and 1 card with errors"; empty when none were. */
export function skippedText({ duplicates, invalid }: Pick<ImportResult, 'duplicates' | 'invalid'>): string {
  return [duplicates > 0 ? plural(duplicates, 'duplicate') : '', invalid > 0 ? plural(invalid, 'card with errors', 'cards with errors') : '']
    .filter(Boolean)
    .join(' and ')
}

/** Lets the browser save a file. */
export function saveFile(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}
