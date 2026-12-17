import type { ReactNode } from 'react'

/**
 * A top-down basketball court (FIBA proportions, 28 x 15 m) drawn as inline SVG, so it scales, needs no image request
 * and passes the strict CSP. Half A is the right half and half B the left half, matching the Hebrew (RTL) reading order.
 * Callers color each half (selection, taken, a team's color) and can lay content over it.
 */
export function CourtDiagram({
  halfAFill = 'transparent',
  halfBFill = 'transparent',
  className = '',
  drawLines = false,
  children,
}: {
  halfAFill?: string
  halfBFill?: string
  className?: string
  /** Animate the court lines being painted in when the drawing appears. */
  drawLines?: boolean
  children?: ReactNode
}) {
  return (
    <div className={`relative ${className}`}>
      <svg viewBox="0 0 280 150" className="block h-auto w-full" aria-hidden="true">
        <defs>
          <linearGradient id="court-wood" x1="0" x2="0" y1="0" y2="1">
            <stop offset="0" stopColor="#3b2410" />
            <stop offset="1" stopColor="#2a190b" />
          </linearGradient>
        </defs>
        <rect x="0" y="0" width="280" height="150" rx="8" fill="url(#court-wood)" />
        <rect x="140" y="0" width="140" height="150" rx="8" fill={halfAFill} className="transition-[fill] duration-200" />
        <rect x="0" y="0" width="140" height="150" rx="8" fill={halfBFill} className="transition-[fill] duration-200" />
        <g fill="none" stroke="#fdba74" strokeOpacity="0.85" strokeWidth="1.5" className={drawLines ? 'court-draw' : undefined}>
          <rect pathLength={1} x="6" y="6" width="268" height="138" rx="2" />
          <line pathLength={1} x1="140" y1="6" x2="140" y2="144" />
          <circle pathLength={1} cx="140" cy="75" r="18" />
          {/* Keys, free-throw circles and three-point arcs at both ends */}
          <rect pathLength={1} x="6" y="50" width="58" height="50" />
          <rect pathLength={1} x="216" y="50" width="58" height="50" />
          <circle pathLength={1} cx="64" cy="75" r="18" />
          <circle pathLength={1} cx="216" cy="75" r="18" />
          <path pathLength={1} d="M6 14 H20 A67.5 67.5 0 0 1 20 136 H6" />
          <path pathLength={1} d="M274 14 H260 A67.5 67.5 0 0 0 260 136 H274" />
          <circle pathLength={1} cx="18" cy="75" r="4" />
          <circle pathLength={1} cx="262" cy="75" r="4" />
        </g>
      </svg>
      {children}
    </div>
  )
}
