import { useEffect, useState } from 'react'

function matchesNow(query: string): boolean {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia(query).matches
}

/**
 * Tracks a CSS media query (e.g. a Tailwind breakpoint) in React state, so a component can render a genuinely
 * different subtree per screen size instead of only hiding one of two with CSS (which would still leave both
 * exposed to assistive tech unless every hidden one is also paired with `aria-hidden`).
 */
export function useMediaQuery(query: string): boolean {
  const [matches, setMatches] = useState(() => matchesNow(query))

  useEffect(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return
    const mql = window.matchMedia(query)
    const onChange = () => setMatches(mql.matches)
    onChange()
    mql.addEventListener('change', onChange)
    return () => mql.removeEventListener('change', onChange)
  }, [query])

  return matches
}
