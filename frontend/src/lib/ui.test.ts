import { describe, expect, it } from 'vitest'
import { buttonClass } from './ui'

describe('buttonClass', () => {
  it('gives destructive text buttons red text and no competing grey one', () => {
    const classes = buttonClass('dangerGhost', 'sm').split(' ')
    expect(classes).toContain('text-red-700')
    expect(classes.filter((c) => /^(dark:)?text-slate-/.test(c))).toEqual([])
  })
})
