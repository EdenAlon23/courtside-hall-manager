import { afterEach, describe, expect, it, vi } from 'vitest'
import { motionSafeScrollBehavior, prefersReducedMotion } from './motion'

function mockMatchMedia(matches: boolean) {
  vi.spyOn(window, 'matchMedia').mockReturnValue({
    matches,
    media: '(prefers-reduced-motion: reduce)',
    onchange: null,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  } as unknown as MediaQueryList)
}

describe('prefersReducedMotion / motionSafeScrollBehavior', () => {
  afterEach(() => vi.restoreAllMocks())

  it('is false (and "smooth") by default, when the OS does not ask for reduced motion', () => {
    mockMatchMedia(false)
    expect(prefersReducedMotion()).toBe(false)
    expect(motionSafeScrollBehavior()).toBe('smooth')
  })

  it('is true (and "auto", no smooth animation) when the OS asks for reduced motion', () => {
    mockMatchMedia(true)
    expect(prefersReducedMotion()).toBe(true)
    expect(motionSafeScrollBehavior()).toBe('auto')
  })
})
