import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import type { Group, SharedDeckDetails } from '../api/groups'
import { mockApi, session, type MockReply } from '../test/fetchMock'
import { deckId, groupId, ownedGroup, sampleDeck, sampleGroup, sampleLeaderboard, sampleSharedDeck } from '../test/fixtures'
import { renderApp } from '../test/renderApp'

type Handlers = NonNullable<Parameters<typeof mockApi>[0]>

const notFound: MockReply = { status: 404, body: { title: 'Resource not found', detail: "Group 'x' was not found." } }

function signedIn(handlers: Handlers) {
  return mockApi({ 'POST /api/auth/refresh': session(), ...handlers })
}

function openGroup(group: Group, handlers: Handlers = {}) {
  const fetchMock = signedIn({
    'GET /api/groups': { body: [] },
    [`GET /api/groups/${groupId}`]: { body: group },
    [`GET /api/groups/${groupId}/leaderboard`]: { body: sampleLeaderboard },
    ...handlers,
  })
  renderApp(`/groups/${groupId}`)
  return fetchMock
}

function sent(fetchMock: ReturnType<typeof mockApi>, method: string, url: string) {
  return fetchMock.mock.calls.filter(([u, init]) => String(u) === url && (init?.method ?? 'GET') === method)
}

describe('GroupsPage', () => {
  it('lists groups with the role, members and decks', async () => {
    signedIn({ 'GET /api/groups': { body: [{ id: groupId, name: 'Biology group', role: 'Owner', memberCount: 3, deckCount: 1 }] } })
    renderApp('/groups')

    const link = await screen.findByRole('link', { name: /Biology group/ })
    expect(link).toHaveAttribute('href', `/groups/${groupId}`)
    expect(within(link).getByText('Owner')).toBeInTheDocument()
    expect(within(link).getByText('3 members · 1 shared deck')).toBeInTheDocument()
  })

  it('shows empty and error states', async () => {
    let fail = true
    signedIn({ 'GET /api/groups': () => (fail ? { status: 500 } : { body: [] }) })
    const user = userEvent.setup()
    renderApp('/groups')

    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your groups.')
    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByText('No groups yet')).toBeInTheDocument()
  })

  it('creates a group and opens it', async () => {
    const fetchMock = signedIn({
      'GET /api/groups': { body: [] },
      'POST /api/groups': { status: 201, body: ownedGroup() },
      [`GET /api/groups/${groupId}`]: { body: ownedGroup() },
    })
    const user = userEvent.setup()
    renderApp('/groups')

    await user.click(await screen.findByRole('button', { name: 'New group' }))
    await user.click(screen.getByRole('button', { name: 'Create group' }))
    expect(screen.getByText('Give the group a name.')).toBeInTheDocument()
    await user.type(screen.getByLabelText('Name'), ' Biology group ')
    await user.click(screen.getByRole('button', { name: 'Create group' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Biology group' })).toBeInTheDocument()
    expect(JSON.parse(sent(fetchMock, 'POST', '/api/groups')[0][1]!.body as string)).toEqual({ name: 'Biology group' })
  })

  it('explains what others will see and why a code does not work, then joins', async () => {
    const replies: MockReply[] = [
      { status: 400, body: { errors: { code: ['No group has this code.'] } } },
      { status: 409, body: { detail: 'This group is full (50 members).' } },
      { status: 429 },
      { body: sampleGroup() },
    ]
    signedIn({
      'GET /api/groups': { body: [] },
      'POST /api/groups/join': () => replies.shift()!,
      [`GET /api/groups/${groupId}`]: { body: sampleGroup() },
    })
    const user = userEvent.setup()
    renderApp('/groups')

    await user.click(await screen.findByRole('button', { name: 'Join with a code' }))
    const dialog = screen.getByRole('dialog', { name: 'Join a group' })
    expect(dialog).toHaveAccessibleDescription(/see your name, how many cards you reviewed this week and your streak/)
    const join = within(dialog).getByRole('button', { name: 'Join group' })
    await user.type(within(dialog).getByLabelText('Join code'), 'abcd')
    await user.click(join)
    expect(within(dialog).getByText(/8 characters/)).toBeInTheDocument()

    await user.type(within(dialog).getByLabelText('Join code'), '-2345')
    await user.click(join)
    expect(await within(dialog).findByText('No group has this code.')).toBeInTheDocument()
    await user.click(join)
    expect(await within(dialog).findByText('This group is full (50 members).')).toBeInTheDocument()
    await user.click(join)
    expect(await within(dialog).findByText(/Too many attempts/)).toBeInTheDocument()
    await user.click(join)
    expect(await screen.findByRole('heading', { level: 1, name: 'Biology group' })).toBeInTheDocument()
  })

  it('needs a signed-in student', async () => {
    mockApi()
    renderApp('/groups')

    expect(await screen.findByRole('heading', { name: 'Welcome back' })).toBeInTheDocument()
  })
})

describe('GroupPage', () => {
  it('offers members only what they may do', async () => {
    openGroup(sampleGroup({ decks: [sampleSharedDeck(), sampleSharedDeck({ deckId: 'mine', title: 'My deck', isMine: true, ownerName: 'Ann Smith' })] }))

    const foreign = await screen.findByRole('article', { name: 'Cell biology' })
    expect(within(foreign).getByText(/Shared by Olena · 2 cards/)).toBeInTheDocument()
    expect(within(foreign).getByRole('button', { name: 'Copy to my decks' })).toBeInTheDocument()
    expect(within(foreign).getByRole('link', { name: 'View Cell biology' })).toHaveAttribute('href', `/groups/${groupId}/decks/${deckId}`)
    expect(within(foreign).queryByRole('button', { name: 'Stop sharing' })).not.toBeInTheDocument()

    const own = screen.getByRole('article', { name: 'My deck' })
    expect(within(own).getByText(/Your deck/)).toBeInTheDocument()
    expect(within(own).getByRole('link', { name: 'My deck' })).toHaveAttribute('href', '/decks/mine')
    expect(within(own).getByRole('button', { name: 'Stop sharing' })).toBeInTheDocument()
    expect(within(own).queryByRole('button', { name: 'Copy to my decks' })).not.toBeInTheDocument()

    expect(screen.getByRole('button', { name: 'Leave group' })).toBeInTheDocument()
    for (const name of ['Rename', 'Delete group', 'New code', 'Remove Olena']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.queryByLabelText('Join code')).not.toBeInTheDocument()
  })

  it('gives the owner the code and the management actions', async () => {
    openGroup(ownedGroup())
    const user = userEvent.setup()

    expect(await screen.findByLabelText('Join code')).toHaveTextContent('ABCD-2345')
    expect(screen.queryByRole('button', { name: 'Leave group' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Remove Ann Smith' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Remove Taras' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Stop sharing' })).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Copy code' }))
    expect(await screen.findByText('Copied')).toBeInTheDocument()
    expect(await navigator.clipboard.readText()).toBe('ABCD-2345')
  })

  it('shows the leaderboard with the own row marked', async () => {
    openGroup(sampleGroup())

    const rows = within(await screen.findByRole('table', { name: 'Leaderboard' })).getAllByRole('row')
    expect(rows.map((r) => r.textContent)).toEqual(['MemberReviewsStreak', '1.Olena123 days', '2.Ann Smith (you)51 day'])
  })

  it('copies a deck and opens the copy', async () => {
    const copy = sampleDeck({ id: 'copy', isCopy: true })
    openGroup(sampleGroup(), { [`POST /api/decks/${deckId}/copy`]: { status: 201, body: copy }, 'GET /api/decks/copy': { body: copy }, 'GET /api/decks/copy/cards': { body: [] } })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Copy to my decks' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
    expect(screen.getByText('Copy')).toBeInTheDocument()
  })

  it('links to an existing copy, and shows why copying failed', async () => {
    let copied = false
    openGroup(sampleGroup(), {
      [`GET /api/groups/${groupId}`]: () => ({ body: sampleGroup({ decks: [sampleSharedDeck({ myCopyId: copied ? 'copy' : null })] }) }),
      [`POST /api/decks/${deckId}/copy`]: () => {
        copied = true
        return { status: 409, body: { detail: 'You already have a copy of this deck.' } }
      },
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Copy to my decks' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('You already have a copy of this deck.')
    expect(await screen.findByRole('link', { name: 'Open my copy of Cell biology' })).toHaveAttribute('href', '/decks/copy')
  })

  it('shares one of the decks that are not shared yet', async () => {
    const chemistry = sampleDeck({ id: 'chem', title: 'Chemistry' })
    const fetchMock = openGroup(sampleGroup(), {
      'GET /api/decks': { body: [sampleDeck(), chemistry] },
      [`POST /api/groups/${groupId}/decks`]: { body: sampleGroup() },
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Share a deck' }))
    const dialog = screen.getByRole('dialog')
    expect(dialog).toHaveAccessibleDescription(/Drafts, study materials and your progress stay private/)
    const choice = await within(dialog).findByRole('radio', { name: /Chemistry/ })
    expect(within(dialog).queryByRole('radio', { name: /Cell biology/ })).not.toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Share deck' })).toBeDisabled()
    await user.click(choice)
    await user.click(within(dialog).getByRole('button', { name: 'Share deck' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(JSON.parse(sent(fetchMock, 'POST', `/api/groups/${groupId}/decks`)[0][1]!.body as string)).toEqual({ deckId: 'chem' })
  })

  it('warns the owner of an archived deck that others cannot see it', async () => {
    openGroup(sampleGroup({ decks: [sampleSharedDeck({ isMine: true, isHidden: true })] }))

    expect(await screen.findByText(/Archived, so other members cannot see it/)).toBeInTheDocument()
  })

  it('removes a member after confirmation', async () => {
    const alone = ownedGroup({ members: ownedGroup().members.slice(0, 1), joinCode: 'WXYZ6789' })
    let removed = false
    openGroup(ownedGroup(), {
      [`GET /api/groups/${groupId}`]: () => ({ body: removed ? alone : ownedGroup() }),
      [`DELETE /api/groups/${groupId}/members/taras`]: () => {
        removed = true
        return { body: alone }
      },
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Remove Taras' }))
    expect(screen.getByRole('dialog')).toHaveAccessibleDescription(/join code is replaced/)
    await user.click(screen.getByRole('button', { name: 'Remove member' }))

    await waitFor(() => expect(screen.queryByText('Taras')).not.toBeInTheDocument())
    expect(screen.getByLabelText('Join code')).toHaveTextContent('WXYZ-6789')
  })

  it.each([
    ['Leave group', sampleGroup(), `POST /api/groups/${groupId}/leave`],
    ['Delete group', ownedGroup(), `DELETE /api/groups/${groupId}`],
  ])('%s leads back to the list', async (label, group, request) => {
    openGroup(group, { [request]: { status: 204 } })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: label }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: label }))

    expect(await screen.findByText('No groups yet')).toBeInTheDocument()
  })

  it('explains a group that cannot be opened', async () => {
    openGroup(sampleGroup(), { [`GET /api/groups/${groupId}`]: notFound })

    expect(await screen.findByText('You cannot open this group')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'My groups' })).toHaveAttribute('href', '/groups')
  })

  it('notices that access was revoked while the page was open', async () => {
    let member = true
    openGroup(sampleGroup({ decks: [sampleSharedDeck({ isMine: true })] }), {
      [`GET /api/groups/${groupId}`]: () => (member ? { body: sampleGroup({ decks: [sampleSharedDeck({ isMine: true })] }) } : notFound),
      [`DELETE /api/groups/${groupId}/decks/${deckId}`]: () => {
        member = false
        return notFound
      },
    })
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Stop sharing' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Stop sharing' }))

    expect(await screen.findByText('You cannot open this group')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('offers a retry when loading fails', async () => {
    openGroup(sampleGroup(), { [`GET /api/groups/${groupId}`]: { status: 500 } })

    expect(await screen.findByText('Could not load this group.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })
})

describe('SharedDeckPage', () => {
  const url = `/groups/${groupId}/decks/${deckId}`
  const details = (overrides: Partial<SharedDeckDetails> = {}): SharedDeckDetails => ({
    groupName: 'Biology group',
    deck: sampleSharedDeck(),
    cards: [
      { id: '1', kind: 'Basic', origin: 'Manual', model: null, isImported: false, front: 'What is a cell?', back: 'The unit of life', explanation: null, content: { kind: 'Basic', question: 'What is a cell?', answer: 'The unit of life' } },
      { id: '2', kind: 'MultipleChoice', origin: 'Ai', model: 'qwen3:8b', isImported: false, front: 'Largest planet?', back: 'Jupiter', explanation: null, content: { kind: 'MultipleChoice', question: 'Largest planet?', options: ['Mars', 'Jupiter'], correctIndex: 1 } },
    ],
    ...overrides,
  })

  it('shows cards read-only with their authorship', async () => {
    signedIn({ [`GET /api${url}`]: { body: details() } })
    renderApp(url)

    expect(await screen.findByRole('heading', { level: 1, name: 'Cell biology' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: '← Biology group' })).toHaveAttribute('href', `/groups/${groupId}`)
    const ai = screen.getByRole('article', { name: 'Largest planet?' })
    expect(within(ai).getByText('AI · qwen3:8b')).toBeInTheDocument()
    expect(within(ai).getByText(/B\. Jupiter/)).toHaveTextContent('(correct)')
    expect(within(ai).queryByRole('button')).not.toBeInTheDocument()
    expect(within(ai).queryByRole('link')).not.toBeInTheDocument()
    expect(screen.getByText(/This deck is read-only/)).toBeInTheDocument()
  })

  it('opens the copy instead of copying twice', async () => {
    signedIn({ [`GET /api${url}`]: { body: details({ deck: sampleSharedDeck({ myCopyId: 'copy' }) }) } })
    renderApp(url)

    expect(await screen.findByRole('link', { name: 'Open my copy' })).toHaveAttribute('href', '/decks/copy')
    expect(screen.queryByRole('button', { name: 'Copy to my decks' })).not.toBeInTheDocument()
  })

  it('cannot copy an empty deck', async () => {
    signedIn({ [`GET /api${url}`]: { body: details({ cards: [] }) } })
    renderApp(url)

    expect(await screen.findByText('No cards yet')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Copy to my decks' })).toBeDisabled()
  })

  it('explains that a deck is no longer shared', async () => {
    signedIn({ [`GET /api${url}`]: notFound })
    renderApp(url)

    expect(await screen.findByText('This deck is not shared with you')).toBeInTheDocument()
  })
})

describe('decks and groups', () => {
  it('marks copies and shared decks in the list', async () => {
    signedIn({ 'GET /api/decks': { body: [sampleDeck({ isCopy: true }), sampleDeck({ id: 'b', title: 'Chemistry', sharedGroupCount: 2 })] } })
    renderApp('/decks')

    expect(within(await screen.findByRole('link', { name: /Cell biology/ })).getByText('Copy')).toBeInTheDocument()
    const shared = screen.getByRole('link', { name: /Chemistry/ })
    expect(within(shared).getByText('Shared with 2 groups')).toBeInTheDocument()
    expect(within(shared).queryByText('Copy')).not.toBeInTheDocument()
  })

  it('says what deleting a shared deck means for groups', async () => {
    const deck = sampleDeck({ sharedGroupCount: 1 })
    signedIn({ [`GET /api/decks/${deckId}`]: { body: deck }, [`GET /api/decks/${deckId}/cards`]: { body: [] } })
    const user = userEvent.setup()
    renderApp(`/decks/${deckId}`)

    await user.click(await screen.findByRole('button', { name: 'Delete' }))
    expect(screen.getByRole('dialog')).toHaveAccessibleDescription(/Study groups lose access; copies members made stay/)
  })
})
