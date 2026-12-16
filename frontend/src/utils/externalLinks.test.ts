import { describe, expect, it } from 'vitest'
import {
  buildIcs,
  escapeIcsText,
  foldIcsLine,
  googleCalendarUrl,
  googleMapsUrl,
  hallLocation,
  toCalendarUtc,
  wazeUrl,
  whatsAppShareUrl,
} from './externalLinks'

const entry = {
  id: 'e1',
  title: 'אימון, קבוצה; א',
  startUtc: '2026-12-20T16:00:00Z',
  endUtc: '2026-12-20T17:30:00Z',
  location: 'מגרש 1, אולם',
}

describe('externalLinks', () => {
  it('encodes Hebrew addresses for Maps and Waze', () => {
    expect(googleMapsUrl('ראשון לציון')).toBe(`https://www.google.com/maps/search/?api=1&query=${encodeURIComponent('ראשון לציון')}`)
    expect(wazeUrl('a b&c')).toBe('https://waze.com/ul?q=a%20b%26c&navigate=yes')
  })

  it('builds a WhatsApp share link without a phone number', () => {
    expect(whatsAppShareUrl('שלום\nעולם')).toBe(`https://wa.me/?text=${encodeURIComponent('שלום\nעולם')}`)
  })

  it('formats UTC times in calendar basic format', () => {
    expect(toCalendarUtc('2026-12-20T16:00:00Z')).toBe('20261220T160000Z')
    expect(toCalendarUtc('2026-12-20T18:00:00+02:00')).toBe('20261220T160000Z')
    expect(() => toCalendarUtc('nope')).toThrow()
  })

  it('builds a Google Calendar template link', () => {
    const url = new URL(googleCalendarUrl(entry))
    expect(url.hostname).toBe('calendar.google.com')
    expect(url.searchParams.get('action')).toBe('TEMPLATE')
    expect(url.searchParams.get('dates')).toBe('20261220T160000Z/20261220T173000Z')
    expect(url.searchParams.get('text')).toBe(entry.title)
    expect(url.searchParams.get('location')).toBe(entry.location)
  })

  it('escapes iCalendar text', () => {
    expect(escapeIcsText('a,b;c\\d\ne')).toBe('a\\,b\\;c\\\\d\\ne')
  })

  it('folds long lines by UTF-8 octets without splitting a letter', () => {
    const line = `SUMMARY:${'א'.repeat(60)}`
    const folded = foldIcsLine(line)
    const encoder = new TextEncoder()
    for (const part of folded.split('\r\n')) expect(encoder.encode(part).length).toBeLessThanOrEqual(75)
    expect(folded.replace(/\r\n /g, '')).toBe(line)
  })

  it('builds a valid VCALENDAR with one VEVENT per entry', () => {
    const ics = buildIcs([entry, { ...entry, id: 'e2' }], 'הלו"ז שלי', new Date('2026-12-16T10:00:00Z'))
    expect(ics.startsWith('BEGIN:VCALENDAR\r\n')).toBe(true)
    expect(ics.endsWith('END:VCALENDAR\r\n')).toBe(true)
    expect(ics.match(/BEGIN:VEVENT/g)).toHaveLength(2)
    expect(ics).toContain('UID:e1@courtside')
    expect(ics).toContain('DTSTART:20261220T160000Z')
    expect(ics).toContain('DTSTAMP:20261216T100000Z')
    expect(ics).toContain('LOCATION:מגרש 1\\, אולם')
  })

  it('joins only the location parts that exist', () => {
    expect(hallLocation('Courtside', null, 'מגרש 2')).toBe('מגרש 2, Courtside')
    expect(hallLocation('Courtside', 'ראשון לציון')).toBe('Courtside, ראשון לציון')
  })
})
