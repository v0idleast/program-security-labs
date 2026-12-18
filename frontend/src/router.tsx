import { Suspense, type ReactNode } from 'react'
import { Navigate, type RouteObject } from 'react-router'
import { RequireAdmin } from './components/admin/RequireAdmin'
import { AppLayout } from './components/AppLayout'
import { RequireAuth } from './components/RequireAuth'
import { LoadingState } from './components/StatePanels'
import type { PageHandle } from './hooks/usePageChange'
import { AdminLayout } from './pages/admin/AdminLayout'
import { AccountPage } from './pages/AccountPage'
import { DecksPage } from './pages/DecksPage'
import { HomePage } from './pages/HomePage'
import {
  AdminAiPage,
  AdminAuditPage,
  AdminUsersPage,
  CardEditorPage,
  DeckPage,
  GroupPage,
  GroupsPage,
  QuizPage,
  ReviewPage,
  SharedDeckPage,
} from './pages/lazyPages'
import { LoginPage } from './pages/LoginPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { RegisterPage } from './pages/RegisterPage'
import { StatisticsRoute } from './pages/StatisticsRoute'

function protect(page: ReactNode) {
  return (
    <RequireAuth>
      <Suspense fallback={<LoadingState label="Loading…" />}>{page}</Suspense>
    </RequireAuth>
  )
}

const page = (title: string): PageHandle => ({ title })

export const routes: RouteObject[] = [
  {
    element: <AppLayout />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'login', handle: page('Log in'), element: <LoginPage /> },
      { path: 'register', handle: page('Create account'), element: <RegisterPage /> },
      {
        path: 'account',
        handle: page('Account'),
        element: protect(<AccountPage />),
      },
      { path: 'decks', handle: page('Decks'), element: protect(<DecksPage />) },
      { path: 'decks/:deckId', handle: page('Deck'), element: protect(<DeckPage />) },
      { path: 'decks/:deckId/cards/new', handle: page('New card'), element: protect(<CardEditorPage />) },
      { path: 'decks/:deckId/cards/:cardId/edit', handle: page('Edit card'), element: protect(<CardEditorPage />) },
      { path: 'review', handle: page('Review'), element: protect(<ReviewPage />) },
      { path: 'groups', handle: page('Groups'), element: protect(<GroupsPage />) },
      { path: 'groups/:groupId', handle: page('Group'), element: protect(<GroupPage />) },
      { path: 'groups/:groupId/decks/:deckId', handle: page('Shared deck'), element: protect(<SharedDeckPage />) },
      { path: 'statistics', handle: page('Statistics'), element: protect(<StatisticsRoute />) },
      { path: 'quizzes/:quizId', handle: page('Quiz'), element: protect(<QuizPage />) },
      {
        path: 'admin',
        element: protect(
          <RequireAdmin>
            <AdminLayout />
          </RequireAdmin>,
        ),
        children: [
          { index: true, element: <Navigate to="/admin/users" replace /> },
          { path: 'users', handle: page('Accounts · Administration'), element: <AdminUsersPage /> },
          { path: 'ai', handle: page('AI · Administration'), element: <AdminAiPage /> },
          { path: 'audit', handle: page('Audit log · Administration'), element: <AdminAuditPage /> },
        ],
      },
      { path: '*', handle: page('Page not found'), element: <NotFoundPage /> },
    ],
  },
]
