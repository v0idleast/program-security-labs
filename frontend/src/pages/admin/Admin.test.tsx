import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { AdminAi, AdminUser, AuditEntry, Page, Usage } from '../../api/admin'
import { mockApi, sampleUser, session } from '../../test/fetchMock'
import { renderApp } from '../../test/renderApp'

const asAdmin = session('token-1', { ...sampleUser, role: 'Admin' })

function account(overrides: Partial<AdminUser> = {}): AdminUser {
  return {
    id: 'u1',
    email: 'olena@uni.test',
    displayName: 'Олена',
    role: 'Student',
    isBlocked: false,
    isSelf: false,
    dailyAiQuota: null,
    effectiveAiQuota: 200,
    aiCardsToday: 3,
    createdAt: '2026-12-01T10:00:00Z',
    twoFactorEnabled: false,
    ...overrides,
  }
}

const me = account({ id: 'me', email: 'admin@uni.test', displayName: 'Boss', role: 'Admin', isSelf: true })

function page<T>(items: T[], overrides: Partial<Page<T>> = {}): Page<T> {
  return { items, total: items.length, page: 1, pageSize: 20, ...overrides }
}

const entry: AuditEntry = {
  id: 'e1',
  timestamp: '2026-12-08T10:00:00Z',
  actor: { id: 'me', displayName: 'Boss', email: 'admin@uni.test' },
  action: 'ChangeAiLimit',
  outcome: 'Success',
  targetType: 'User',
  targetId: 'u1',
  targetUser: { id: 'u1', displayName: 'Олена', email: 'olena@uni.test' },
  details: 'AI cards per day: default → 7',
}

const model = { name: 'qwen3:8b', label: 'Qwen3 8B', description: null, isDefault: true, isInstalled: true, secondsPerCardFast: 5, secondsPerCardSlow: 10, sizeBytes: 5_225_388_164, build: '8.2B Q4_K_M' }

const ai: AdminAi = {
  provider: 'Ollama',
  isPaid: false,
  isAvailable: true,
  reason: null,
  models: [model, { ...model, name: 'qwen3:4b', label: 'Qwen3 4B', isDefault: false, isInstalled: false, sizeBytes: null, build: null }],
  defaultDailyQuota: 200,
  maxCardsPerJob: 30,
  requestTimeoutSeconds: 180,
  activeJobs: 1,
}

const usage: Usage = {
  totals: { users: 12, blockedUsers: 1, decks: 30, cards: 400, documents: 8, reviews: 1500, groups: 2 },
  jobs: 4,
  failedJobs: 1,
  fallbackJobs: 2,
  aiCards: 1234,
  ruleCards: 5,
  seconds: 90,
  inputTokens: 10_000,
  outputTokens: 2_345,
  daily: [{ date: '2026-12-08', aiCards: 1234, ruleCards: 5 }],
  models: [{ model: 'qwen3:8b', jobs: 4, aiCards: 1234 }],
}

function calls(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => u === url && (init?.method ?? 'GET') === method)
}

describe('access', () => {
  it('shows students neither the menu item nor the pages', async () => {
    const fetchMock = mockApi({ 'POST /api/auth/refresh': session() })
    renderApp('/admin/users')

    expect(await screen.findByRole('heading', { name: 'For administrators only' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Admin' })).not.toBeInTheDocument()
    expect(fetchMock.mock.calls.some(([url]) => String(url).includes('/admin'))).toBe(false)
  })

  it('sends guests to sign in', async () => {
    mockApi()
    renderApp('/admin/audit')

    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
  })

  it('opens the accounts for administrators', async () => {
    mockApi({ 'POST /api/auth/refresh': asAdmin, 'GET /api/admin/users?page=1': { body: page([me]) } })
    renderApp('/admin')

    expect(await screen.findByRole('article', { name: 'Boss' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Admin' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Accounts' })).toHaveAttribute('aria-current', 'page')
  })
})

describe('accounts', () => {
  it('blocks only after asking, and never offers to block yourself', async () => {
    let blocked = false
    const fetchMock = mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/users?page=1': () => ({ body: page([me, account({ isBlocked: blocked })]) }),
      'POST /api/admin/users/u1/block': () => {
        blocked = true
        return { body: account({ isBlocked: true }) }
      },
      'POST /api/admin/users/u1/unblock': () => {
        blocked = false
        return { body: account() }
      },
    })
    const user = userEvent.setup()
    renderApp('/admin/users')

    expect(within(await screen.findByRole('article', { name: 'Boss' })).queryByRole('button', { name: /block/i })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Block Олена' }))
    const dialog = screen.getByRole('dialog', { name: 'Block Олена?' })
    expect(dialog).toHaveTextContent('signed out everywhere')
    await user.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    expect(calls(fetchMock, 'POST', '/api/admin/users/u1/block')).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Block Олена' }))
    await user.click(screen.getByRole('button', { name: 'Block account' }))
    await user.click(await screen.findByRole('button', { name: 'Unblock Олена' }))
    expect(await screen.findByRole('button', { name: 'Block Олена' })).toBeInTheDocument()
  })

  it('shows why blocking failed', async () => {
    mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/users?page=1': { body: page([account()]) },
      'POST /api/admin/users/u1/block': { status: 409, body: { detail: 'You cannot block your own account.' } },
    })
    const user = userEvent.setup()
    renderApp('/admin/users')

    await user.click(await screen.findByRole('button', { name: 'Block Олена' }))
    await user.click(screen.getByRole('button', { name: 'Block account' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('You cannot block your own account.')
  })

  it('searches, filters and turns pages', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/users?page=1': { body: page([account()], { total: 45 }) },
      'GET /api/admin/users?page=2': { body: page([account({ displayName: 'Second page' })], { total: 45, page: 2 }) },
      'GET /api/admin/users?blocked=true&page=1': { body: page([]) },
      [`GET /api/admin/users?search=${encodeURIComponent('оле')}&blocked=true&page=1`]: { body: page([account({ displayName: 'Found' })]) },
    })
    const user = userEvent.setup()
    renderApp('/admin/users')

    expect(await screen.findByText('45 accounts · page 1 of 3')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()
    await user.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByRole('article', { name: 'Second page' })).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Status'), 'Blocked')
    expect(await screen.findByText('No accounts found')).toBeInTheDocument()
    await user.type(screen.getByRole('searchbox', { name: 'Search accounts' }), 'оле')
    expect(await screen.findByRole('article', { name: 'Found' })).toBeInTheDocument()
    expect(calls(fetchMock, 'GET', `/api/admin/users?search=${encodeURIComponent('о')}&blocked=true&page=1`)).toHaveLength(0)
  })

  it('sets and clears the AI limit', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/users?page=1': { body: page([account({ dailyAiQuota: 50, effectiveAiQuota: 50 })]) },
      'PUT /api/admin/users/u1/quota': { body: account() },
    })
    const sent = () => calls(fetchMock, 'PUT', '/api/admin/users/u1/quota').map(([, init]) => JSON.parse(init!.body as string))
    const user = userEvent.setup()
    renderApp('/admin/users')

    expect(await screen.findByText(/3 of 50 \(own limit\)/)).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'AI limit of Олена' }))
    const field = screen.getByLabelText('AI cards per day')
    await user.clear(field)
    await user.type(field, '1001')
    await user.click(screen.getByRole('button', { name: 'Save limit' }))
    expect(screen.getByText('Enter a whole number from 0 to 1,000.')).toBeInTheDocument()

    await user.clear(field)
    await user.type(field, '0')
    await user.click(screen.getByRole('button', { name: 'Save limit' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    await user.click(screen.getByRole('button', { name: 'AI limit of Олена' }))
    await user.click(screen.getByLabelText('Default of the server'))
    await user.click(screen.getByRole('button', { name: 'Save limit' }))
    await waitFor(() => expect(sent()).toEqual([{ dailyAiQuota: 0 }, { dailyAiQuota: null }]))
  })

  it('shows an error with retry', async () => {
    mockApi({ 'POST /api/auth/refresh': asAdmin, 'GET /api/admin/users?page=1': { status: 500 } })
    renderApp('/admin/users')

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load the accounts.')
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})

describe('AI and usage', () => {
  it('shows provider, models, limits and usage', async () => {
    mockApi({ 'POST /api/auth/refresh': asAdmin, 'GET /api/admin/ai': { body: ai }, 'GET /api/admin/usage?days=30': { body: usage } })
    renderApp('/admin/ai')

    const provider = await screen.findByRole('region', { name: 'AI provider' })
    expect(within(provider).getByText('Available')).toBeInTheDocument()
    expect(within(provider).getByText('Free')).toBeInTheDocument()
    const [big, small] = within(within(provider).getByRole('list', { name: 'Models' })).getAllByRole('listitem')
    expect(big).toHaveTextContent('Qwen3 8Bqwen3:8bDefaultInstalled8.2B Q4_K_M · 4.9 GB')
    expect(small).toHaveTextContent('Not installed')
    expect(provider).toHaveTextContent('Default daily limit200 AI cards')

    expect((await screen.findAllByText('1,234')).length).toBeGreaterThan(0)
    expect(screen.getByText('10,000 read, 2,345 written')).toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'System' })).toHaveTextContent('Reviews1,500')
  })

  it('explains that students can go on without Ollama', async () => {
    mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/ai': { body: { ...ai, isAvailable: false, reason: 'Ollama is not running, so the AI model cannot be used.' } },
      'GET /api/admin/usage?days=30': { body: { ...usage, aiCards: 0, ruleCards: 0, daily: [], models: [] } },
    })
    renderApp('/admin/ai')

    expect(await screen.findByText(/Ollama is not running/)).toHaveTextContent('Students can still generate rule-based cards.')
    expect(await screen.findByText('No cards were generated in this period.')).toBeInTheDocument()
  })
})

describe('audit log', () => {
  it('lists entries and filters them', async () => {
    mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/audit?page=1': {
        body: page([entry, { ...entry, id: 'e2', actor: null, action: 'SignIn', outcome: 'Denied', details: 'Wrong password.' }]),
      },
      'GET /api/admin/audit?outcome=Denied&page=1': { body: page([]) },
    })
    const user = userEvent.setup()
    renderApp('/admin/audit')

    const [change, signIn] = within(await screen.findByRole('list', { name: 'Audit log' })).getAllByRole('listitem')
    expect(change).toHaveTextContent('Boss (admin@uni.test) → Олена (olena@uni.test)')
    expect(change).toHaveTextContent('default → 7')
    expect(within(change).getByText('Done')).toBeInTheDocument()
    expect(signIn).toHaveTextContent('Not signed in → Олена')
    expect(within(signIn).getByText('Refused')).toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Outcome'), 'Refused')
    expect(await screen.findByText('No entries')).toBeInTheDocument()
  })

  it('shows the activity of one account', async () => {
    mockApi({
      'POST /api/auth/refresh': asAdmin,
      'GET /api/admin/audit?userId=u1&page=1': { body: page([entry]) },
      'GET /api/admin/users/u1': { body: account() },
      'GET /api/admin/audit?page=1': { body: page([entry, { ...entry, id: 'e2' }]) },
    })
    const user = userEvent.setup()
    renderApp('/admin/audit?user=u1')

    expect(await screen.findByText('Олена', { selector: 'strong' })).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Show all accounts' }))
    expect(await screen.findByText('2 entries')).toBeInTheDocument()
  })
})
