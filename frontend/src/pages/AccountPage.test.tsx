import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { mockApi, sampleUser, session } from '../test/fetchMock'
import { renderApp } from '../test/renderApp'

const signedIn = { 'POST /api/auth/refresh': session(), 'GET /api/auth/me': { body: sampleUser } }
const enabled = { isEnabled: true, enabledAt: '2026-12-18T10:00:00Z', recoveryCodesLeft: 10, isRequired: false }

function bodyOf(fetchMock: ReturnType<typeof mockApi>, url: string) {
  return JSON.parse(fetchMock.mock.calls.find(([u, init]) => u === url && init?.method === 'POST')![1]!.body as string)
}

describe('two-factor sign-in', () => {
  it('asks for the code after the password and signs in only then', async () => {
    const fetchMock = mockApi({
      'POST /api/auth/login': { status: 202, body: { challengeToken: 'ch', expiresAt: '2026-12-18T10:05:00Z' } },
      'POST /api/auth/login/two-factor': (init) => (String(init?.body).includes('123456') ? session() : { status: 401, body: { detail: 'The code is wrong or was already used.' } }),
    })
    const user = userEvent.setup()
    renderApp('/login')
    await user.type(screen.getByLabelText('Email'), 'ann@uni.test')
    await user.type(screen.getByLabelText('Password'), 'correct-horse-7')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'Enter your code' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    await user.type(screen.getByLabelText('Code'), '000000')
    await user.click(screen.getByRole('button', { name: 'Confirm' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('The code is wrong or was already used.')

    await user.type(screen.getByLabelText('Code'), '123456')
    await user.click(screen.getByRole('button', { name: 'Confirm' }))
    expect(await screen.findByRole('button', { name: 'Sign out' })).toBeInTheDocument()
    expect(bodyOf(fetchMock, '/api/auth/login/two-factor').challengeToken).toBe('ch')
  })

  it('is turned on with password and code, and shows the recovery codes until they are saved', async () => {
    let on = false
    mockApi({
      ...signedIn,
      'GET /api/auth/two-factor': () => ({ body: on ? enabled : { ...enabled, isEnabled: false, enabledAt: null } }),
      'POST /api/auth/two-factor/setup': { body: { secret: 'ABCDEFGH', uri: 'otpauth://totp/StudyForge:ann?secret=ABCDEFGH' } },
      'POST /api/auth/two-factor/enable': () => {
        on = true
        return { body: { session: session('token-2').body, recoveryCodes: ['AAAAA-BBBBB', 'CCCCC-DDDDD'] } }
      },
    })
    const user = userEvent.setup()
    renderApp('/account')

    await user.click(await screen.findByRole('button', { name: 'Turn on' }))
    const dialog = screen.getByRole('dialog', { name: 'Turn on two-factor sign-in' })
    await user.type(within(dialog).getByLabelText('Password'), 'correct-horse-7')
    await user.click(within(dialog).getByRole('button', { name: 'Continue' }))
    expect(await within(dialog).findByText('ABCD EFGH')).toBeInTheDocument()
    expect(within(dialog).getByTitle('QR code for the authenticator app')).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText('Code from the app'), '123456')
    await user.click(within(dialog).getByRole('button', { name: 'Turn on' }))

    const codes = await screen.findByRole('dialog', { name: 'Save your recovery codes' })
    expect(codes).toHaveTextContent('AAAAA-BBBBB')
    await user.keyboard('{Escape}')
    expect(codes).toBeInTheDocument()
    expect(within(codes).getByRole('button', { name: 'Done' })).toBeDisabled()
    await user.click(within(codes).getByLabelText('I have saved the codes'))
    await user.click(within(codes).getByRole('button', { name: 'Done' }))
    expect(await screen.findByText(/Recovery codes left: 10/)).toBeInTheDocument()
  })

  it('needs both factors to be turned off, and cannot be turned off by those who need it', async () => {
    const fetchMock = mockApi({
      ...signedIn,
      'GET /api/auth/two-factor': { body: enabled },
      'POST /api/auth/two-factor/disable': { status: 400, body: { errors: { code: ['The code is wrong or was already used.'] } } },
    })
    const user = userEvent.setup()
    const view = renderApp('/account')
    await user.click(await screen.findByRole('button', { name: 'Turn off' }))
    const dialog = screen.getByRole('dialog', { name: 'Turn off two-factor sign-in?' })
    await user.type(within(dialog).getByLabelText('Password'), 'correct-horse-7')
    await user.type(within(dialog).getByLabelText('Code'), '111111')
    await user.click(within(dialog).getByRole('button', { name: 'Turn off' }))
    expect(await within(dialog).findByText('The code is wrong or was already used.')).toBeInTheDocument()
    expect(bodyOf(fetchMock, '/api/auth/two-factor/disable')).toEqual({ password: 'correct-horse-7', code: '111111' })
    view.unmount()

    mockApi({ ...signedIn, 'GET /api/auth/two-factor': { body: { ...enabled, isRequired: true, recoveryCodesLeft: 2 } } })
    renderApp('/account')
    expect(await screen.findByText(/Make new recovery codes before/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Turn off' })).not.toBeInTheDocument()
  })

  it('keeps an administrator without it out of the administration', async () => {
    mockApi({ 'POST /api/auth/refresh': session('token-1', { ...sampleUser, role: 'Admin', mustSetUpTwoFactor: true }) })
    renderApp('/admin/users')

    expect(await screen.findByText('Turn on two-factor sign-in first')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Open account settings' })).toHaveAttribute('href', '/account')
  })
})

describe('password change', () => {
  it('checks the new password, shows errors of the server and goes on with the new session', async () => {
    let tries = 0
    const fetchMock = mockApi({
      ...signedIn,
      'POST /api/auth/password': () => (tries++ === 0 ? { status: 400, body: { errors: { currentPassword: ['This is not your present password.'] } } } : session('token-2')),
    })
    const user = userEvent.setup()
    renderApp('/account')
    await user.type(await screen.findByLabelText('Present password'), 'wrong')
    await user.type(screen.getByLabelText('New password'), 'another-horse-8')
    await user.type(screen.getByLabelText('Repeat new password'), 'different')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(screen.getByText('Passwords do not match.')).toBeInTheDocument()
    expect(tries).toBe(0)

    await user.clear(screen.getByLabelText('Repeat new password'))
    await user.type(screen.getByLabelText('Repeat new password'), 'another-horse-8')
    await user.click(screen.getByRole('button', { name: 'Change password' }))
    expect(await screen.findByText('This is not your present password.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Change password' }))

    expect(await screen.findByText(/All other devices were signed out/)).toBeInTheDocument()
    expect(screen.getByLabelText('Present password')).toHaveValue('')
    expect(bodyOf(fetchMock, '/api/auth/password').newPassword).toBe('another-horse-8')
  })
})
