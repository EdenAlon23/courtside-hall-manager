/**
 * Query key roots shared by several hooks. A write invalidates roots, so one booking change refreshes the calendar, the lists,
 * the reports, the practice linked to it and the home page.
 */
export const BOOKINGS_ROOT = ['bookings'] as const
export const TEAMS_ROOT = ['teams'] as const
export const EVENTS_ROOT = ['events'] as const
export const HOME_ROOT = ['home'] as const
/** The start of `useRsvpReport`'s key: refreshed by anything that can change an answer or an event. */
export const RSVP_REPORT_ROOT = [...TEAMS_ROOT, 'rsvp-report'] as const
