import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { mockApi } from '../test/fetchMock'
import { renderApp } from '../test/renderApp'

describe('HomePage', () => {
  it('shows the backend version when the API is healthy', async () => {
    const fetchMock = mockApi()

    renderApp('/')

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Turn lectures into lasting memory')
    expect(await screen.findByText('Backend healthy · v1.0.0')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledWith('/api/health', expect.anything())
  })

  it('tells the user when the API cannot be reached', async () => {
    mockApi({ 'GET /api/health': { status: 503, body: { title: 'Service Unavailable' } } })

    renderApp('/')

    expect(await screen.findByText(/Backend unreachable/)).toBeInTheDocument()
  })
})
