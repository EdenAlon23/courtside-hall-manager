/**
 * Tracks API requests that are still in flight, so the UI can tell "the server is waking up" apart from "nothing happens".
 * The free Render instance sleeps after 15 idle minutes and the first request then waits ~30-60 s while it boots.
 * A plain module store (no React import) keeps apiClient framework-free; components read it with useSyncExternalStore.
 */
type Listener = () => void

const startedAt = new Map<number, number>()
const listeners = new Set<Listener>()
let nextId = 0
let oldestStart: number | null = null

function publish(): void {
  oldestStart = startedAt.size === 0 ? null : Math.min(...startedAt.values())
  listeners.forEach((listener) => listener())
}

/** Wraps one request: it counts as pending until it settles, whatever the outcome. */
export async function trackRequest<T>(request: () => Promise<T>): Promise<T> {
  const id = nextId++
  startedAt.set(id, Date.now())
  publish()
  try {
    return await request()
  } finally {
    startedAt.delete(id)
    publish()
  }
}

export function subscribeRequestActivity(listener: Listener): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** Start time (ms) of the oldest request still in flight, or null when idle. */
export function getOldestPendingStart(): number | null {
  return oldestStart
}
