import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, sampleUser, session } from '../test/fetchMock'
import { renderApp } from '../test/renderApp'

describe('LoginPage', () => {
  it('signs in and shows the user in the header', async () => {
    const fetchMock = mockApi({ 'POST /api/auth/login': session() })
    const user = userEvent.setup()
    renderApp('/login')

    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'correct-horse-7')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Hello, ' + sampleUser.displayName)
    const loginCall = fetchMock.mock.calls.find(([url]) => url === '/api/auth/login')
    expect(JSON.parse(loginCall![1]!.body as string)).toEqual({ email: 'ann@uni.test', password: 'correct-horse-7' })
  })

  it('shows the server message when credentials are wrong', async () => {
    mockApi({ 'POST /api/auth/login': { status: 401, body: { detail: 'Invalid email or password.' } } })
    const user = userEvent.setup()
    renderApp('/login')

    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'nope')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Invalid email or password.')
  })

  it('validates fields before calling the API', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    renderApp('/login')

    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(screen.getByText('Enter your email address.')).toBeInTheDocument()
    expect(screen.getByText('Enter your password.')).toBeInTheDocument()
    expect(screen.getByLabelText('Email')).toHaveAttribute('aria-invalid', 'true')
    expect(fetchMock.mock.calls.some(([url]) => url === '/api/auth/login')).toBe(false)
  })

  it('can reveal the password', async () => {
    mockApi()
    const user = userEvent.setup()
    renderApp('/login')

    await user.click(screen.getByRole('button', { name: 'Show password' }))

    expect(screen.getByLabelText('Password')).toHaveAttribute('type', 'text')
  })
})

describe('RegisterPage', () => {
  it('checks password rules and confirmation on the client', async () => {
    mockApi()
    const user = userEvent.setup()
    renderApp('/register')

    await user.type(screen.getByLabelText('Display name'), 'Ann')
    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'onlyletters')
    await user.type(screen.getByLabelText('Confirm password'), 'different1')
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(screen.getByText('Include at least one letter and one digit.')).toBeInTheDocument()
    expect(screen.getByText('Passwords do not match.')).toBeInTheDocument()
  })

  it('shows field errors returned by the API', async () => {
    mockApi({
      'POST /api/auth/register': { status: 400, body: { title: 'Invalid', errors: { Email: ['Email is already used.'] } } },
    })
    const user = userEvent.setup()
    renderApp('/register')

    await user.type(screen.getByLabelText('Display name'), 'Ann')
    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'correct-horse-7')
    await user.type(screen.getByLabelText('Confirm password'), 'correct-horse-7')
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByText('Email is already used.')).toBeInTheDocument()
  })

  it('creates the account and signs the user in', async () => {
    mockApi({ 'POST /api/auth/register': { status: 201, ...session() } })
    const user = userEvent.setup()
    renderApp('/register')

    await user.type(screen.getByLabelText('Display name'), 'Ann Smith')
    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'correct-horse-7')
    await user.type(screen.getByLabelText('Confirm password'), 'correct-horse-7')
    await user.click(screen.getByRole('button', { name: 'Create account' }))

    expect(await screen.findByRole('heading', { name: `Hello, ${sampleUser.displayName}` })).toBeInTheDocument()
  })
})

describe('protected routes and session', () => {
  it('sends anonymous users to login and returns them after signing in', async () => {
    mockApi({ 'POST /api/auth/login': session(), 'GET /api/auth/me': { body: sampleUser } })
    const user = userEvent.setup()
    renderApp('/account')

    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'correct-horse-7')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'Account' })).toBeInTheDocument()
    expect(await screen.findByText(sampleUser.email)).toBeInTheDocument()
  })

  it('restores the session from the refresh cookie and sends the bearer token', async () => {
    const fetchMock = mockApi({ 'POST /api/auth/refresh': session('restored'), 'GET /api/auth/me': { body: sampleUser } })
    renderApp('/account')

    expect(await screen.findByText(sampleUser.email)).toBeInTheDocument()
    const meCall = fetchMock.mock.calls.find(([url]) => url === '/api/auth/me')
    expect((meCall![1]!.headers as Record<string, string>).Authorization).toBe('Bearer restored')
  })

  it('refreshes an expired access token once and retries the request', async () => {
    let meCalls = 0
    let refreshCalls = 0
    mockApi({
      'POST /api/auth/refresh': () => session(`token-${++refreshCalls}`),
      'GET /api/auth/me': (init) => {
        meCalls++
        const auth = (init?.headers as Record<string, string> | undefined)?.Authorization
        return auth === 'Bearer token-2' ? { body: sampleUser } : { status: 401 }
      },
    })
    renderApp('/account')

    expect(await screen.findByText(sampleUser.email)).toBeInTheDocument()
    expect(meCalls).toBe(2)
    expect(refreshCalls).toBe(2)
  })

  it('signs out and clears the session', async () => {
    const fetchMock = mockApi({ 'POST /api/auth/refresh': session() })
    const user = userEvent.setup()
    renderApp('/')

    await user.click(await screen.findByRole('button', { name: 'Sign out' }))

    expect(await screen.findAllByRole('link', { name: 'Log in' })).not.toHaveLength(0)
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => url === '/api/auth/logout')).toBe(true))
  })
})

describe('rate limiting', () => {
  it('explains a 429 response in plain words', async () => {
    mockApi({ 'POST /api/auth/login': { status: 429, body: { title: 'Too Many Requests', status: 429 } } })
    const user = userEvent.setup()
    renderApp('/login')

    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'whatever1')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many attempts. Please wait a minute and try again.')
  })
})
