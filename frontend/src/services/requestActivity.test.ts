import { describe, expect, it } from 'vitest'
import { getOldestPendingStart, subscribeRequestActivity, trackRequest } from './requestActivity'

describe('requestActivity', () => {
  it('reports a pending request until it settles, also on failure', async () => {
    let notified = 0
    const unsubscribe = subscribeRequestActivity(() => notified++)
    let finish!: () => void
    const pending = trackRequest(() => new Promise<void>((resolve) => (finish = resolve)))
    expect(getOldestPendingStart()).not.toBeNull()
    finish()
    await pending
    expect(getOldestPendingStart()).toBeNull()

    await expect(trackRequest(() => Promise.reject(new Error('down')))).rejects.toThrow('down')
    expect(getOldestPendingStart()).toBeNull()
    expect(notified).toBe(4)
    unsubscribe()
  })
})
