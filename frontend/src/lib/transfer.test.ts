import { describe, expect, it } from 'vitest'
import { skippedText, validateImportFile } from './transfer'

describe('validateImportFile', () => {
  it.each(['deck.json', 'Колода.CSV', 'a.b.csv'])('accepts %s', (name) => expect(validateImportFile({ name, size: 10 })).toBeNull())

  it.each([
    ['deck.xlsx', 10, 'Choose a .json or .csv file.'],
    ['csv', 10, 'Choose a .json or .csv file.'],
    ['deck.csv', 0, 'The file is empty.'],
    ['deck.csv', 5 * 1024 * 1024 + 1, 'The file is larger than 5 MB.'],
  ])('refuses %s of %d bytes', (name, size, message) => expect(validateImportFile({ name, size })).toBe(message))
})

describe('skippedText', () => {
  it.each([
    [0, 0, ''],
    [1, 0, '1 duplicate'],
    [0, 2, '2 cards with errors'],
    [2, 1, '2 duplicates and 1 card with errors'],
  ])('%d duplicates, %d invalid', (duplicates, invalid, text) => expect(skippedText({ duplicates, invalid })).toBe(text))
})
