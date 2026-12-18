import { describe, expect, it } from 'vitest'
import { documentSummary, formatBytes, isPending, validateFile, validatePastedText } from './documents'
import { sampleDocument } from '../test/fixtures'

describe('validateFile', () => {
  it.each([
    ['lecture.pdf', 1000],
    ['NOTES.DOCX', 1000],
    ['notes.txt', 1],
    ['readme.md', 10],
    ['exact.pdf', 10 * 1024 * 1024],
  ])('accepts %s', (name, size) => {
    expect(validateFile({ name, size })).toBeNull()
  })

  it.each([
    ['slides.pptx', 10, 'Unsupported file type. Upload a PDF, DOCX or TXT file.'],
    ['noextension', 10, 'Unsupported file type. Upload a PDF, DOCX or TXT file.'],
    ['old.doc', 10, 'Old Word documents (.doc) are not supported. Save the file as .docx and upload it again.'],
    ['empty.txt', 0, 'The file is empty.'],
    ['huge.pdf', 10 * 1024 * 1024 + 1, 'The file is larger than 10 MB.'],
  ])('rejects %s', (name, size, message) => {
    expect(validateFile({ name, size })).toBe(message)
  })
})

describe('validatePastedText', () => {
  it('requires 20 to 200 000 characters ignoring surrounding spaces', () => {
    expect(validatePastedText('   short text   ')).toBe('Paste at least 20 characters of text.')
    expect(validatePastedText('Клітина — основна одиниця життя.')).toBeNull()
    expect(validatePastedText('a'.repeat(200_001))).toBe('Paste at most 200,000 characters of text.')
  })
})

describe('formatting', () => {
  it('formats sizes', () => {
    expect(formatBytes(512)).toBe('512 B')
    expect(formatBytes(35_000)).toBe('34 KB')
    expect(formatBytes(3 * 1024 * 1024)).toBe('3.0 MB')
  })

  it('summarises a document', () => {
    expect(documentSummary(sampleDocument())).toBe('PDF · 2 pages · 34 KB · 8 sections')
    expect(documentSummary(sampleDocument({ isPasted: true, fileType: 'PlainText', pageCount: null, chunkCount: 1, sizeBytes: 900 }))).toBe(
      'Pasted text · 900 B · 1 section',
    )
    expect(documentSummary(sampleDocument({ fileType: 'Docx', pageCount: null, chunkCount: 0, status: 'Uploaded' }))).toBe('Word · 34 KB')
  })

  it('knows which statuses are still being processed', () => {
    expect(['Uploaded', 'Extracting', 'Generating'].every((s) => isPending(s as never))).toBe(true)
    expect(['Chunked', 'Ready', 'Failed'].some((s) => isPending(s as never))).toBe(false)
  })
})
