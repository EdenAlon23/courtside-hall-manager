/**
 * Keyless integrations: every link here is a public URL scheme (Google Maps, Waze, Google Calendar, WhatsApp) or a file
 * the browser builds itself (.ics), so nothing needs an API key and no user data is sent until the user clicks.
 */

/** One calendar entry in the shape both Google Calendar and .ics need. Times are UTC ISO strings from the API. */
export interface CalendarEntry {
  id: string
  title: string
  startUtc: string
  endUtc: string
  location?: string | null | undefined
  details?: string | null | undefined
}

const enc = encodeURIComponent

export const googleMapsUrl = (address: string): string => `https://www.google.com/maps/search/?api=1&query=${enc(address)}`

export const wazeUrl = (address: string): string => `https://waze.com/ul?q=${enc(address)}&navigate=yes`

/** wa.me with no number opens WhatsApp's contact picker, so the user chooses who gets it. */
export const whatsAppShareUrl = (text: string): string => `https://wa.me/?text=${enc(text)}`

/** "2026-12-16T18:00:00Z" → "20261216T180000Z" (the basic format both Google Calendar and RFC 5545 use). */
export function toCalendarUtc(iso: string): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) throw new Error(`Invalid date: ${iso}`)
  return date
    .toISOString()
    .replace(/[-:]/g, '')
    .replace(/\.\d{3}/, '')
}

export function googleCalendarUrl(entry: CalendarEntry): string {
  const params = new URLSearchParams({
    action: 'TEMPLATE',
    text: entry.title,
    dates: `${toCalendarUtc(entry.startUtc)}/${toCalendarUtc(entry.endUtc)}`,
  })
  if (entry.details) params.set('details', entry.details)
  if (entry.location) params.set('location', entry.location)
  return `https://calendar.google.com/calendar/render?${params.toString()}`
}

/** RFC 5545 §3.3.11: backslash, semicolon, comma and newlines must be escaped in TEXT values. */
export const escapeIcsText = (value: string): string =>
  value.replace(/\\/g, '\\\\').replace(/;/g, '\\;').replace(/,/g, '\\,').replace(/\r?\n/g, '\\n')

/**
 * RFC 5545 §3.1: lines longer than 75 octets are folded with CRLF + space. Counting octets (not characters) matters
 * for Hebrew, where each letter is 2 bytes in UTF-8; we never split inside a character.
 */
export function foldIcsLine(line: string): string {
  const encoder = new TextEncoder()
  const parts: string[] = []
  let current = ''
  let bytes = 0
  for (const char of line) {
    const size = encoder.encode(char).length
    // The first line may hold 75 octets; continuation lines start with a space, leaving 74.
    const limit = parts.length === 0 ? 75 : 74
    if (bytes + size > limit) {
      parts.push(current)
      current = ''
      bytes = 0
    }
    current += char
    bytes += size
  }
  parts.push(current)
  return parts.join('\r\n ')
}

/** A VCALENDAR with one VEVENT per entry. UIDs are stable, so importing the file again updates instead of duplicating. */
export function buildIcs(entries: CalendarEntry[], calendarName: string, now: Date = new Date()): string {
  const stamp = toCalendarUtc(now.toISOString())
  const lines = ['BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//Courtside//Hall Manager//HE', 'CALSCALE:GREGORIAN', 'METHOD:PUBLISH']
  lines.push(`X-WR-CALNAME:${escapeIcsText(calendarName)}`)
  for (const entry of entries) {
    lines.push(
      'BEGIN:VEVENT',
      `UID:${entry.id}@courtside`,
      `DTSTAMP:${stamp}`,
      `DTSTART:${toCalendarUtc(entry.startUtc)}`,
      `DTEND:${toCalendarUtc(entry.endUtc)}`,
      `SUMMARY:${escapeIcsText(entry.title)}`,
    )
    if (entry.location) lines.push(`LOCATION:${escapeIcsText(entry.location)}`)
    if (entry.details) lines.push(`DESCRIPTION:${escapeIcsText(entry.details)}`)
    lines.push('END:VEVENT')
  }
  lines.push('END:VCALENDAR')
  return lines.map(foldIcsLine).join('\r\n') + '\r\n'
}

/** Saves the calendar as a file; phones open it straight in their calendar app. */
export function downloadIcs(fileName: string, ics: string): void {
  const url = URL.createObjectURL(new Blob([ics], { type: 'text/calendar;charset=utf-8' }))
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  document.body.append(anchor)
  anchor.click()
  anchor.remove()
  // Revoke on the next tick: the download has already started by then.
  setTimeout(() => URL.revokeObjectURL(url), 0)
}

/** Joins the hall name and address into the single "location" string calendars and maps understand. */
export const hallLocation = (hallName: string | undefined, address: string | null | undefined, extra?: string | null): string =>
  [extra, hallName, address].filter((part): part is string => Boolean(part && part.trim())).join(', ')
