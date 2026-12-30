import { useEffect, useRef, type RefObject } from 'react'
import { useLocation } from 'react-router'
import { documentTitle } from '../utils/pageTitle'

/**
 * A single-page app never reloads, so after a navigation the browser neither changes the tab title nor moves focus.
 * This does both: screen-reader and keyboard users land in the new page's content instead of on the link they left.
 */
export function usePageChange(contentRef: RefObject<HTMLElement | null>, isSignedIn = false): void {
  const { pathname } = useLocation()
  const previousPath = useRef(pathname)

  useEffect(() => {
    document.title = documentTitle(pathname, isSignedIn)
    if (previousPath.current === pathname) return // first load: leave focus where the browser put it
    previousPath.current = pathname
    contentRef.current?.focus({ preventScroll: true })
  }, [pathname, isSignedIn, contentRef])
}
