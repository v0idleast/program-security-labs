import { useEffect, useRef, type RefObject } from 'react'
import { useLocation, useMatches } from 'react-router'

/** Title of a page, set as `handle` of its route. */
export interface PageHandle {
  title: string
}

/**
 * What a browser does on every page load and a single-page app must do itself: set the window title, and move the focus from the link
 * that was followed to the new page, so that screen readers announce it and Tab continues there.
 */
export function usePageChange(main: RefObject<HTMLElement | null>) {
  const { pathname } = useLocation()
  const title = useMatches()
    .map((match) => (match.handle as PageHandle | undefined)?.title)
    .findLast((t) => t !== undefined)
  const previous = useRef(pathname)

  useEffect(() => {
    document.title = title ? `${title} · StudyForge` : 'StudyForge'
  }, [title])

  useEffect(() => {
    if (previous.current === pathname) return
    previous.current = pathname
    // A page that has put the focus into one of its fields keeps it.
    if (!main.current?.contains(document.activeElement)) main.current?.focus({ preventScroll: true })
    window.scrollTo?.(0, 0)
  }, [pathname, main])
}
