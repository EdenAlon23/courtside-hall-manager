import { afterEach, describe, expect, it } from 'vitest'
import { applyLang } from './index'
import { dataText, localizeData, seedText } from './dataText'

// The server files that store Hebrew data: the demo seed, the hall's seeded address and the event title bookings create.
const serverSources = import.meta.glob(
  [
    '../../../backend/src/Courtside.Data/Seed/DemoDataSeeder.cs',
    '../../../backend/src/Courtside.Data/Configurations/UserConfiguration.cs',
    '../../../backend/src/Courtside.Services/Bookings/BookingService.cs',
  ],
  { query: '?raw', import: 'default', eager: true },
) as Record<string, string>

const HEBREW = /[֐-׿]/
const LITERAL = /"((?:[^"\\]|\\.)*)"/g

/** Hebrew string literals stored as data, skipping comments and the prefix checks the seeder runs on names. */
function hebrewLiterals(code: string): string[] {
  const noComments = code.replace(/\/\/\/?.*$/gm, '')
  return [...noComments.matchAll(LITERAL)]
    .map((m) => m[1] ?? '')
    .filter((s) => HEBREW.test(s))
    .filter((s) => !['איתי', 'חצי מגרש'].includes(s))
}

describe('demo data in English', () => {
  afterEach(() => applyLang('he'))

  it('reads the server files', () => {
    expect(Object.keys(serverSources)).toHaveLength(3)
  })

  it('has English for every Hebrew value the server seeds or writes', () => {
    const missing: string[] = []
    for (const code of Object.values(serverSources)) {
      for (const literal of hebrewLiterals(code)) {
        const english = dataText(literal)
        if (english === literal || HEBREW.test(english)) missing.push(literal)
      }
    }
    expect(missing).toEqual([])
  })

  it('translates numbered courts the manager adds', () => {
    expect(dataText('מגרש 7')).toBe('Court 7')
    expect(dataText('המגרש של יוסי')).toBe('המגרש של יוסי')
  })

  it('replaces demo names inside longer text', () => {
    expect(dataText('Dear הפועל נוער players, see you on מגרש 2')).toBe('Dear Hapoel Youth players, see you on Court 2')
    expect(dataText('Hi נועם לוי (דמו)!')).toBe('Hi Noam Levi (demo)!')
  })

  it('leaves what people typed about a booking, and translates only the demo sentences when showing them', () => {
    applyLang('en')
    const booking = { notes: 'אימון במגרש 2 עם הפועל נוער', cancellationReason: 'מגרש 1', courtName: 'מגרש 1' }
    expect(localizeData(booking)).toEqual({ ...booking, courtName: 'Court 1' })
    expect(seedText('אירוע פרטי (דמו)')).toBe('Private event (demo)')
    expect(seedText('מגרש 1')).toBe('מגרש 1')
  })

  it('localizes nested responses only in English', () => {
    const body = [{ id: 'x', courtName: 'מגרש 1', team: { name: 'הפועל נוער (דמו)' }, price: 180 }]
    expect(localizeData(body)).toBe(body)
    applyLang('en')
    expect(localizeData(body)).toEqual([{ id: 'x', courtName: 'Court 1', team: { name: 'Hapoel Youth (demo)' }, price: 180 }])
  })
})
