/** Path data on a 24px grid, drawn as 1.75px rounded lines. */
const PATHS = {
  home: 'M3 11.5 12 4l9 7.5M5.5 9.5V20h13V9.5M10 20v-5.5h4V20',
  calendar: 'M4 6.5h16V20H4zM4 11h16M8 3.5v5M16 3.5v5',
  schedule: 'M4 6.5h16V20H4zM4 11h16M8 3.5v5M16 3.5v5M9 15.5l2 2 4-4',
  bookings: 'M6 5h12v16H6zM9 3h6v4H9zM9 11.5h6M9 15.5h6',
  teams:
    'M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7M2.5 20a6.5 6.5 0 0 1 13 0M16 4.3a3.5 3.5 0 0 1 0 6.4M18 14.2a6.5 6.5 0 0 1 3.5 5.8',
  stats: 'M4 20h16M7 20v-7M12 20V5M17 20v-10',
  courts: 'M3 5h18v14H3zM12 5v14M12 14.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5M3 9h3.5v6H3M21 9h-3.5v6H21',
  hall: 'M9 4 3.5 6v14L9 18l6 2 5.5-2V4L15 6zM9 4v14M15 6v14',
  mail: 'M3.5 6h17v12.5h-17zM4 7l8 6 8-6',
  more: 'M4 7h16M4 12h16M4 17h16',
  payments: 'M3.5 6.5h17v12h-17zM3.5 10.5h17M7 15h3',
  utilization: 'M4 17a8 8 0 1 1 16 0M12 17l4-5M4 20h16',
  users: 'M12 11.5a4 4 0 1 0 0-8 4 4 0 0 0 0 8M4.5 20.5a7.5 7.5 0 0 1 15 0',
  profile: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18M12 13a3 3 0 1 0 0-6 3 3 0 0 0 0 6M6.5 18.8a6.5 6.5 0 0 1 11 0',
  audit: 'M12 3l7.5 3v5.5c0 4.5-3 8-7.5 9.5-4.5-1.5-7.5-5-7.5-9.5V6zM9 12l2.2 2.2L15.5 10',
  settings: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 9.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5M9 19.5a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5',
  logout: 'M10 4H5v16h5M9.5 12H20M16 8l4 4-4 4',
  privacy: 'M6 10.5h12V20H6zM8.5 10.5V8a3.5 3.5 0 0 1 7 0v2.5',
  phone: 'M6 3.5h3.5L11 8 8.8 9.6a12 12 0 0 0 5.6 5.6L16 13l4.5 1.5V18a2.5 2.5 0 0 1-2.7 2.5A16 16 0 0 1 3.5 6.2 2.5 2.5 0 0 1 6 3.5',
  chat: 'M4 20l1.3-4A8 8 0 1 1 8.4 19z',
  share: 'M12 15V4M8 7.5 12 4l4 3.5M5 12v8h14v-8',
  chevronStart: 'M14.5 5.5 8 12l6.5 6.5',
  chevronEnd: 'M9.5 5.5 16 12l-6.5 6.5',
  chevronDown: 'M5.5 9.5 12 16l6.5-6.5',
  alert: 'M12 4 2.5 20h19zM12 10v4.5M12 17.2v.1',
  plus: 'M12 5v14M5 12h14',
  check: 'M5 12.5l4.5 4.5L19 7.5',
} as const

export type IconName = keyof typeof PATHS

/** Decorative line icon in the text color. Always next to a text label or inside a control that has an accessible name. */
export function Icon({ name, className = 'size-5' }: { name: IconName; className?: string }) {
  return (
    <svg
      viewBox="0 0 24 24"
      className={`shrink-0 ${className}`}
      fill="none"
      stroke="currentColor"
      strokeWidth="1.75"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      <path d={PATHS[name]} />
    </svg>
  )
}
