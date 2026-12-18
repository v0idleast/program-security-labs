import { lazy } from 'react'

// Loaded on first use, to keep the start of the app small.
export const GroupsPage = lazy(() => import('./GroupsPage').then((m) => ({ default: m.GroupsPage })))
export const GroupPage = lazy(() => import('./GroupPage').then((m) => ({ default: m.GroupPage })))
export const AdminUsersPage = lazy(() => import('./admin/AdminUsersPage').then((m) => ({ default: m.AdminUsersPage })))
export const AdminAiPage = lazy(() => import('./admin/AdminAiPage').then((m) => ({ default: m.AdminAiPage })))
export const AdminAuditPage = lazy(() => import('./admin/AdminAuditPage').then((m) => ({ default: m.AdminAuditPage })))
export const SharedDeckPage = lazy(() => import('./SharedDeckPage').then((m) => ({ default: m.SharedDeckPage })))
export const QuizPage = lazy(() => import('./QuizPage').then((m) => ({ default: m.QuizPage })))
export const DeckPage = lazy(() => import('./DeckPage').then((m) => ({ default: m.DeckPage })))
export const CardEditorPage = lazy(() => import('./CardEditorPage').then((m) => ({ default: m.CardEditorPage })))
export const ReviewPage = lazy(() => import('./ReviewPage').then((m) => ({ default: m.ReviewPage })))
