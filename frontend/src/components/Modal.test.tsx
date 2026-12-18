import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { Modal } from './Modal'

function Page({ removeOpener = false, autoFocus = false }: { removeOpener?: boolean; autoFocus?: boolean }) {
  const [open, setOpen] = useState(false)
  const [busy, setBusy] = useState(false)
  return (
    <main tabIndex={-1}>
      {!(removeOpener && open) && (
        <button type="button" onClick={() => setOpen(true)}>
          Open
        </button>
      )}
      {open && (
        <Modal title="Dialog" onClose={() => setOpen(false)}>
          {autoFocus ? <input aria-label="Name" autoFocus /> : <button type="button">First</button>}
          <button type="button" disabled={busy} onClick={() => setBusy(true)}>
            Save
          </button>
        </Modal>
      )}
      <button type="button">Behind</button>
    </main>
  )
}

describe('Modal', () => {
  it('keeps the focus inside, closes with Escape and gives the focus back', async () => {
    const user = userEvent.setup()
    render(<Page />)
    await user.click(screen.getByRole('button', { name: 'Open' }))

    expect(screen.getByRole('button', { name: 'First' })).toHaveFocus()
    await user.tab({ shift: true })
    expect(screen.getByRole('button', { name: 'Save' })).toHaveFocus()
    await user.tab()
    expect(screen.getByRole('button', { name: 'First' })).toHaveFocus()

    await user.keyboard('{Escape}')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Open' })).toHaveFocus()
  })

  it('gives the focus back also when a field inside took it by itself', async () => {
    const user = userEvent.setup()
    render(<Page autoFocus />)
    await user.click(screen.getByRole('button', { name: 'Open' }))
    expect(screen.getByRole('textbox', { name: 'Name' })).toHaveFocus()

    await user.keyboard('{Escape}')

    expect(screen.getByRole('button', { name: 'Open' })).toHaveFocus()
  })

  it('does not let the focus escape when the pressed button gets disabled', async () => {
    const user = userEvent.setup()
    render(<Page />)
    await user.click(screen.getByRole('button', { name: 'Open' }))
    await user.click(screen.getByRole('button', { name: 'Save' }))
    document.body.focus()
    ;(document.activeElement as HTMLElement | null)?.blur()

    await user.tab()

    expect(screen.getByRole('button', { name: 'First' })).toHaveFocus()
  })

  it('moves the focus to the page when the button that opened it is gone', async () => {
    const user = userEvent.setup()
    render(<Page removeOpener />)
    await user.click(screen.getByRole('button', { name: 'Open' }))

    await user.keyboard('{Escape}')

    expect(screen.getByRole('main')).toHaveFocus()
  })
})
