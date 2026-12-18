import { useId } from 'react'

/**
 * A shaded basketball drawn as inline SVG: pebbled leather texture, the eight-panel seam pattern
 * (equator, meridian and the two curved side seams) and a soft highlight, so it reads as a real ball at any size.
 * Ids come from useId so several balls on one page don't share gradients.
 */
export function Basketball({ className = '' }: { className?: string }) {
  const id = useId().replace(/:/g, '')
  const body = `bb-body-${id}`
  const pebble = `bb-pebble-${id}`
  const shine = `bb-shine-${id}`
  const clip = `bb-clip-${id}`
  return (
    <svg viewBox="0 0 100 100" className={className} aria-hidden="true">
      <defs>
        <radialGradient id={body} cx="38%" cy="32%" r="72%">
          <stop offset="0%" stopColor="#fdba74" />
          <stop offset="45%" stopColor="#f97316" />
          <stop offset="85%" stopColor="#c2410c" />
          <stop offset="100%" stopColor="#7c2d12" />
        </radialGradient>
        <pattern id={pebble} width="4" height="4" patternUnits="userSpaceOnUse">
          <circle cx="1" cy="1" r="0.7" fill="#431407" opacity="0.25" />
          <circle cx="3" cy="3" r="0.7" fill="#431407" opacity="0.25" />
        </pattern>
        <radialGradient id={shine} cx="34%" cy="26%" r="34%">
          <stop offset="0%" stopColor="#fff" stopOpacity="0.55" />
          <stop offset="100%" stopColor="#fff" stopOpacity="0" />
        </radialGradient>
        <clipPath id={clip}>
          <circle cx="50" cy="50" r="46" />
        </clipPath>
      </defs>
      <circle cx="50" cy="50" r="46" fill={`url(#${body})`} />
      <circle cx="50" cy="50" r="46" fill={`url(#${pebble})`} />
      <g clipPath={`url(#${clip})`} fill="none" stroke="#1c0a03" strokeWidth="2.6" strokeLinecap="round">
        <path d="M2 47 Q50 60 98 47" />
        <path d="M53 2 Q41 50 53 98" />
        <path d="M17 10 Q42 50 17 90" />
        <path d="M86 12 Q60 50 86 88" />
      </g>
      <circle cx="50" cy="50" r="46" fill={`url(#${shine})`} />
      <circle cx="50" cy="50" r="46" fill="none" stroke="#431407" strokeOpacity="0.6" strokeWidth="1.5" />
    </svg>
  )
}
