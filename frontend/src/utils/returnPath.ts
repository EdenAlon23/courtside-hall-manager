/** Where to go after signing in: the page in the router state, and only ever a page of this site. */
export function returnPath(state: unknown): string {
  const from = typeof state === 'object' && state !== null && 'from' in state ? state.from : null
  if (typeof from !== 'string' || !from.startsWith('/')) return '/'
  try {
    // The browser's own parser decides: "//host", "/\host" and "/<tab>/host" all lead to another site.
    const url = new URL(from, window.location.origin)
    return url.origin === window.location.origin ? url.pathname + url.search + url.hash : '/'
  } catch {
    return '/'
  }
}
