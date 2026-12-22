/**
 * People who ask their OS for less motion should never get a programmatic smooth scroll either (`index.css`
 * already turns off CSS transitions/animations for them; this is the equivalent for `Element.scrollIntoView`).
 */
export function prefersReducedMotion(): boolean {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches
}

/** The `behavior` to pass to `scrollIntoView`/`scrollTo`: smooth, unless the user asked for reduced motion. */
export function motionSafeScrollBehavior(): ScrollBehavior {
  return prefersReducedMotion() ? 'auto' : 'smooth'
}
