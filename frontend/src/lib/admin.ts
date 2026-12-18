import { maxAiQuota, type AuditAction, type AuditEntry, type AuditUser } from '../api/admin'

export const actionLabels: Record<AuditAction, string> = {
  Register: 'Account created',
  SignIn: 'Sign-in',
  GenerateCards: 'Card generation',
  DeleteDeck: 'Deck deleted',
  DeleteDocument: 'Material deleted',
  DeleteGroup: 'Group deleted',
  BlockUser: 'Account blocked',
  UnblockUser: 'Account unblocked',
  ChangeAiLimit: 'AI limit changed',
  ChangePassword: 'Password changed',
  EnableTwoFactor: 'Two-factor sign-in turned on',
  DisableTwoFactor: 'Two-factor sign-in turned off',
  RenewRecoveryCodes: 'Recovery codes replaced',
  ResetTwoFactor: 'Two-factor sign-in reset',
}

const targetLabels: Record<AuditEntry['targetType'], string> = { User: 'Account', Deck: 'Deck', Document: 'Material', Group: 'Group', GenerationJob: 'Generation job' }

export function userName(user: AuditUser): string {
  return user.displayName ? `${user.displayName} (${user.email})` : `Deleted account ${shortId(user.id)}`
}

/** What an entry is about: the account, or the kind and id of something whose name is private. */
export function targetName(entry: AuditEntry): string {
  return entry.targetUser ? userName(entry.targetUser) : `${targetLabels[entry.targetType]} ${shortId(entry.targetId)}`
}

/** Who did it. A refused sign-in has no actor: nobody was signed in yet. */
export function actorName(entry: AuditEntry): string {
  if (entry.actor) return userName(entry.actor)
  return entry.action === 'SignIn' ? 'Not signed in' : 'Server'
}

function shortId(id: string): string {
  return id.slice(0, 8)
}

/** Reads the AI limit field; text = what is wrong with it. */
export function parseQuota(value: string): number | string {
  const quota = Number(value)
  return value.trim() !== '' && Number.isInteger(quota) && quota >= 0 && quota <= maxAiQuota ? quota : `Enter a whole number from 0 to ${maxAiQuota.toLocaleString('en')}.`
}
