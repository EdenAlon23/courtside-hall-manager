/**
 * Decorative half-court lines behind every page, plus two soft orange glows.
 * Fixed and pointer-events-none, so it never affects layout, scrolling or clicks; hidden from screen readers.
 */
export function CourtBackdrop() {
  return (
    <div aria-hidden="true" className="pointer-events-none fixed inset-0 -z-10 overflow-hidden">
      <div className="absolute -top-40 start-1/2 size-[40rem] -translate-x-1/2 rounded-full bg-brand-500/10 blur-3xl" />
      <div className="absolute -bottom-48 -start-40 size-[32rem] rounded-full bg-brand-600/10 blur-3xl" />
      <svg
        viewBox="0 0 500 470"
        preserveAspectRatio="xMidYMax meet"
        className="absolute inset-x-0 bottom-0 mx-auto h-[85vh] w-full max-w-5xl opacity-[0.09]"
        fill="none"
        stroke="#F97316"
        strokeWidth="2"
      >
        <rect x="10" y="10" width="480" height="450" />
        <path d="M30 460V320a220 220 0 0 1 440 0v140" />
        <rect x="170" y="270" width="160" height="190" />
        <circle cx="250" cy="270" r="60" />
        <path d="M190 270a60 60 0 0 1 120 0" strokeDasharray="8 8" />
        <circle cx="250" cy="10" r="60" />
        <path d="M225 420h50M250 420v-12" />
        <circle cx="250" cy="400" r="9" />
      </svg>
      <div className="absolute inset-0 bg-[radial-gradient(ellipse_at_top,transparent_0%,var(--color-surface)_75%)] opacity-60" />
    </div>
  )
}
