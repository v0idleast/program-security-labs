import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useId, useRef, useState, type DragEvent } from 'react'
import { ApiError } from '../../api/client'
import { documentKeys, uploadDocument } from '../../api/documents'
import { acceptedFiles, validateFile } from '../../lib/documents'
import { errorMessage } from '../../lib/ui'
import { FormAlert } from '../forms/FormAlert'
import { Spinner } from '../Spinner'

/**
 * Drop zone and file picker. Files are checked in the browser first (type, size), then uploaded one
 * after another; each failure is listed with its file name, successful files appear in the list below.
 */
export function UploadZone({ deckId }: { deckId: string }) {
  const queryClient = useQueryClient()
  const inputId = useId()
  const input = useRef<HTMLInputElement>(null)
  const [dragging, setDragging] = useState(false)
  const [current, setCurrent] = useState<string | null>(null)
  const [errors, setErrors] = useState<string[]>([])

  const upload = useMutation({
    mutationFn: async (files: File[]) => {
      const failures: string[] = []
      for (const file of files) {
        const problem = validateFile(file)
        if (problem) {
          failures.push(`${file.name}: ${problem}`)
          continue
        }
        setCurrent(file.name)
        try {
          await uploadDocument(deckId, file)
          await queryClient.invalidateQueries({ queryKey: documentKeys.list(deckId) })
        } catch (error) {
          failures.push(`${file.name}: ${uploadError(error)}`)
        }
      }
      return failures
    },
    onMutate: () => setErrors([]),
    onSettled: (failures) => {
      setCurrent(null)
      setErrors(failures ?? [])
    },
  })

  function start(files: FileList | null) {
    if (files && files.length > 0 && !upload.isPending) upload.mutate(Array.from(files))
    if (input.current) input.current.value = ''
  }

  function onDrop(event: DragEvent<HTMLLabelElement>) {
    event.preventDefault()
    setDragging(false)
    start(event.dataTransfer.files)
  }

  return (
    <div className="space-y-3">
      <label
        htmlFor={inputId}
        onDragOver={(event) => {
          event.preventDefault()
          setDragging(true)
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={`flex cursor-pointer flex-col items-center gap-2 rounded-xl border-2 border-dashed px-4 py-8 text-center transition focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-indigo-500 ${
          dragging
            ? 'border-indigo-500 bg-indigo-50 dark:border-indigo-400 dark:bg-indigo-500/10'
            : 'border-slate-300 hover:border-indigo-400 hover:bg-slate-50 dark:border-slate-700 dark:hover:border-indigo-500 dark:hover:bg-slate-800/50'
        } ${upload.isPending ? 'pointer-events-none opacity-70' : ''}`}
      >
        {upload.isPending ? (
          <span role="status" className="flex items-center gap-2 text-sm font-medium text-slate-700 dark:text-slate-200">
            <Spinner /> Uploading {current ?? 'files'}…
          </span>
        ) : (
          <>
            <svg viewBox="0 0 24 24" className="size-8 text-slate-400 dark:text-slate-500" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden="true">
              <path d="M12 16V4m0 0-4 4m4-4 4 4" strokeLinecap="round" strokeLinejoin="round" />
              <path d="M4 15v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3" strokeLinecap="round" />
            </svg>
            <span className="text-sm font-medium text-slate-800 dark:text-slate-100">
              Drop lecture files here or <span className="text-indigo-600 underline dark:text-indigo-400">choose files</span>
            </span>
            <span className="text-xs text-slate-500 dark:text-slate-400">PDF with selectable text, DOCX or TXT · up to 10 MB each</span>
          </>
        )}
        <input
          ref={input}
          id={inputId}
          type="file"
          multiple
          accept={acceptedFiles}
          className="sr-only"
          aria-label="Upload lecture files"
          disabled={upload.isPending}
          onChange={(event) => start(event.target.files)}
        />
      </label>
      {errors.map((message) => (
        <FormAlert key={message} message={message} />
      ))}
    </div>
  )
}

/** The server's reason for refusing a file (validation problems carry it under `file`). */
function uploadError(error: unknown): string {
  if (error instanceof ApiError && error.fieldErrors.file) return error.fieldErrors.file
  return errorMessage(error, 'The upload failed. Please try again.')
}
