import { useRef } from 'react'
import { Link, NavLink, Outlet } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import { usePageChange } from '../hooks/usePageChange'
import { Logo } from './Logo'
import { ThemeToggle } from './ThemeToggle'
import { UserMenu } from './UserMenu'

const navItems = [
  { to: '/', label: 'Home', end: true, auth: false },
  { to: '/decks', label: 'Decks', end: false, auth: true },
  { to: '/review', label: 'Review', end: false, auth: true },
  { to: '/groups', label: 'Groups', end: false, auth: true },
  { to: '/statistics', label: 'Statistics', end: false, auth: true },
]

export function AppLayout() {
  const { user } = useAuth()
  const main = useRef<HTMLElement>(null)
  usePageChange(main)

  return (
    <div className="flex min-h-dvh flex-col">
      <a
        href="#content"
        onClick={(event) => {
          event.preventDefault()
          main.current?.focus()
        }}
        className="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:rounded-lg focus:bg-indigo-600 focus:px-4 focus:py-2 focus:text-sm focus:font-semibold focus:text-white"
      >
        Skip to content
      </a>
      <header className="sticky top-0 z-10 border-b border-slate-200 bg-white/80 backdrop-blur dark:border-slate-800 dark:bg-slate-900/80">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-2 px-4 py-2 md:h-14 md:flex-nowrap md:gap-4 md:py-0">
          <Link to="/" className="mr-auto shrink-0 md:mr-0">
            <Logo />
          </Link>
          <nav aria-label="Main" className="order-last flex w-full items-center gap-1 overflow-x-auto pt-1 md:order-none md:w-auto md:flex-1 md:pt-0">
            {navItems
              .filter((item) => !item.auth || user)
              .map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  `rounded-md px-2 py-1.5 text-sm font-medium transition lg:px-3 ${
                    isActive
                      ? 'bg-indigo-50 text-indigo-700 dark:bg-indigo-500/15 dark:text-indigo-300'
                      : 'text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800'
                  }`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
          <UserMenu />
          <ThemeToggle />
        </div>
      </header>

      <main id="content" ref={main} tabIndex={-1} className="outline-none mx-auto w-full max-w-5xl flex-1 px-4 py-8">
        <Outlet />
      </main>

      <footer className="border-t border-slate-200 py-4 text-center text-xs text-slate-500 dark:border-slate-800 dark:text-slate-400">
        StudyForge — study smarter with spaced repetition
      </footer>
    </div>
  )
}
