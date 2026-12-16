import { useEffect, useState, useSyncExternalStore } from 'react'
import { getOldestPendingStart, subscribeRequestActivity } from '../services/requestActivity'

/** True while some API request has been pending longer than `thresholdMs` (default 2.5 s). */
export function useSlowServer(thresholdMs = 2500): boolean {
  const oldestStart = useSyncExternalStore(subscribeRequestActivity, getOldestPendingStart)
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    if (oldestStart === null) return
    const id = window.setInterval(() => setNow(Date.now()), 500)
    return () => window.clearInterval(id)
  }, [oldestStart])

  return oldestStart !== null && now - oldestStart >= thresholdMs
}
