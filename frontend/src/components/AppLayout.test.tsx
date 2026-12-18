import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { THEME_STORAGE_KEY } from '../lib/theme'
import { mockApi } from '../test/fetchMock'
import { renderApp } from '../test/renderApp'

describe('AppLayout', () => {
  beforeEach(() => {
    mockApi()
  })

  it('toggles between light and dark theme and remembers the choice', async () => {
    const user = userEvent.setup()
    renderApp('/')

    await user.click(screen.getByRole('button', { name: 'Switch to dark theme' }))
    expect(document.documentElement).toHaveClass('dark')
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark')

    await user.click(screen.getByRole('button', { name: 'Switch to light theme' }))
    expect(document.documentElement).not.toHaveClass('dark')
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('light')
  })

  it('starts in the saved theme', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'dark')

    renderApp('/')

    expect(document.documentElement).toHaveClass('dark')
  })

  it('renders a 404 page for unknown routes inside the layout', () => {
    renderApp('/no-such-page')

    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeInTheDocument()
    expect(screen.getByRole('navigation', { name: 'Main' })).toBeInTheDocument()
  })
})
