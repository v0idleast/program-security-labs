import type { CardContent, CardKind, CardOrigin } from './cards'
import { apiGet, apiRequest } from './client'
import type { Deck } from './decks'

export type GroupRole = 'Owner' | 'Member'

export interface GroupSummary {
  id: string
  name: string
  role: GroupRole
  memberCount: number
  deckCount: number
}

export interface GroupMember {
  userId: string
  displayName: string
  role: GroupRole
  joinedAt: string
}

export interface SharedDeck {
  deckId: string
  title: string
  subject: string | null
  tags: string[]
  ownerName: string
  isMine: boolean
  /** Archived, so only its owner still sees it in the group. */
  isHidden: boolean
  /** Accepted cards. */
  cardCount: number
  sharedAt: string
  /** The viewer's own copy, if there is one. */
  myCopyId: string | null
}

export interface Group {
  id: string
  name: string
  role: GroupRole
  /** Only the owner gets it. */
  joinCode: string | null
  members: GroupMember[]
  decks: SharedDeck[]
}

/** A card of someone else's deck: content only, without learning state or lecture text. */
export interface SharedCard {
  id: string
  kind: CardKind
  origin: CardOrigin
  model: string | null
  /** Read from a file, so origin and model are unverified. */
  isImported: boolean
  front: string
  back: string
  explanation: string | null
  content: CardContent
}

export interface SharedDeckDetails {
  groupName: string
  deck: SharedDeck
  cards: SharedCard[]
}

export interface LeaderboardEntry {
  rank: number
  userId: string
  displayName: string
  reviews: number
  streak: number
  isMe: boolean
}

export interface Leaderboard {
  weekStart: string
  entries: LeaderboardEntry[]
}

/** Limits shared with the API (StudyGroup entity). */
export const groupLimits = { name: 60 } as const

export const groupKeys = {
  all: ['groups'] as const,
  list: ['groups', 'list'] as const,
  detail: (id: string) => ['groups', 'detail', id] as const,
  leaderboard: (id: string) => ['groups', 'detail', id, 'leaderboard'] as const,
  deck: (id: string, deckId: string) => ['groups', 'detail', id, 'deck', deckId] as const,
}

export function fetchGroups(signal?: AbortSignal): Promise<GroupSummary[]> {
  return apiGet<GroupSummary[]>('/groups', signal)
}

export function fetchGroup(id: string, signal?: AbortSignal): Promise<Group> {
  return apiGet<Group>(`/groups/${id}`, signal)
}

export function fetchLeaderboard(id: string, signal?: AbortSignal): Promise<Leaderboard> {
  return apiGet<Leaderboard>(`/groups/${id}/leaderboard`, signal)
}

export function fetchSharedDeck(id: string, deckId: string, signal?: AbortSignal): Promise<SharedDeckDetails> {
  return apiGet<SharedDeckDetails>(`/groups/${id}/decks/${deckId}`, signal)
}

export function createGroup(name: string): Promise<Group> {
  return apiRequest<Group>('/groups', { method: 'POST', body: { name } })
}

export function joinGroup(code: string): Promise<Group> {
  return apiRequest<Group>('/groups/join', { method: 'POST', body: { code } })
}

export function renameGroup(id: string, name: string): Promise<Group> {
  return apiRequest<Group>(`/groups/${id}`, { method: 'PUT', body: { name } })
}

export function replaceJoinCode(id: string): Promise<Group> {
  return apiRequest<Group>(`/groups/${id}/join-code`, { method: 'POST' })
}

export function removeMember(id: string, userId: string): Promise<Group> {
  return apiRequest<Group>(`/groups/${id}/members/${userId}`, { method: 'DELETE' })
}

export function shareDeck(id: string, deckId: string): Promise<Group> {
  return apiRequest<Group>(`/groups/${id}/decks`, { method: 'POST', body: { deckId } })
}

export function unshareDeck(id: string, deckId: string): Promise<Group> {
  return apiRequest<Group>(`/groups/${id}/decks/${deckId}`, { method: 'DELETE' })
}

export function leaveGroup(id: string): Promise<void> {
  return apiRequest<void>(`/groups/${id}/leave`, { method: 'POST' })
}

export function deleteGroup(id: string): Promise<void> {
  return apiRequest<void>(`/groups/${id}`, { method: 'DELETE' })
}

/** Copies a deck shared with the student into their own decks. */
export function copyDeck(deckId: string): Promise<Deck> {
  return apiRequest<Deck>(`/decks/${deckId}/copy`, { method: 'POST' })
}
