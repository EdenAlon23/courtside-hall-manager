import { intlLocale } from '../i18n'
const HALL_TIME_ZONE = 'Asia/Jerusalem'

/** Formats an ISO timestamp as Israeli date + 24h time in the hall's time zone, e.g. "08/12/2026, 20:00". */
export function formatHallDateTime(iso: string): string {
  return new Intl.DateTimeFormat(intlLocale(), {
    timeZone: HALL_TIME_ZONE,
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(new Date(iso))
}
