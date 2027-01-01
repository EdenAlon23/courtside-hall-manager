import { getLang } from './index'

/**
 * English for the Hebrew *data* the server ships with: the demo seed (courts, teams, players, accounts, the welcome
 * message) and the few titles the server writes itself ("אימון"). UI text goes through `t()`; this covers values that
 * come from the database, so English mode shows no Hebrew on a fresh demo. Text that people type themselves stays as
 * typed, because guessing a translation of a real name would be worse than showing it.
 *
 * Applied once, in apiClient, to every JSON response while the UI is in English (see `localizeData`).
 */
export const DATA_EN: Record<string, string> = {
  // Accounts
  'מנהל האולם (דמו)': 'Hall Manager (demo)',
  'מאיה המאמנת (דמו)': 'Maya the Coach (demo)',
  'עומר השחקן (דמו)': 'Omer the Player (demo)',
  // Courts
  'מגרש מלא, פרקט, 2 סלים מקצועיים': 'Full court, parquet, 2 pro hoops',
  'מגרש מלא, פרקט': 'Full court, parquet',
  'חצי מגרש, מתאים לאימוני נוער': 'Half court, suited to youth practice',
  // Teams
  'הפועל נוער (דמו)': 'Hapoel Youth (demo)',
  'מכבי בוגרים (דמו)': 'Maccabi Seniors (demo)',
  בוגרים: 'Seniors',
  // Players
  'נועם לוי (דמו)': 'Noam Levi (demo)',
  'איתי כהן (דמו)': 'Itai Cohen (demo)',
  'יואב מזרחי (דמו)': 'Yoav Mizrahi (demo)',
  'דניאל פרץ (דמו)': 'Daniel Peretz (demo)',
  'רון אברהם (דמו)': 'Ron Avraham (demo)',
  'עידו שפירא (דמו)': 'Ido Shapira (demo)',
  'תומר ביטון (דמו)': 'Tomer Biton (demo)',
  'הורה של איתי (דמו)': "Itai's parent (demo)",
  // Events, bookings and messages
  אימון: 'Practice',
  'אימון קבוצתי': 'Team practice',
  'אירוע פרטי (דמו)': 'Private event (demo)',
  'ברוכים הבאים לעונה': 'Welcome to the season',
  'היי לכולם! מעכשיו כל האימונים וההודעות של הקבוצה כאן. תאשרו הגעה לאימון הקרוב. מאיה':
    "Hi everyone! From now on all of the team's practices and messages are here. Please confirm for the next practice. Maya",
  // Hall
  'ראשון לציון': 'Rishon LeZion',
  'כוכבי השרון (דמו)': 'Sharon Stars (demo)',
  'נמרי הדרום (דמו)': 'Southern Tigers (demo)',
  'ברקי העמק (דמו)': 'Valley Lightning (demo)',
  'גלי החוף (דמו)': 'Coast Waves (demo)',
}

/** "מגרש 4" → "Court 4", for courts the manager adds with the default naming. */
const COURT_NUMBER = /^מגרש\s*(\d+)$/

const DEMO_SUFFIX = ' (דמו)'

/**
 * Demo names inside longer text (an AI draft that greets "הפועל נוער"), with and without the "(דמו)" tag,
 * longest first so "הפועל נוער (דמו)" wins over "הפועל נוער".
 */
const DEMO_NAMES: [string, string][] = Object.entries(DATA_EN)
  .filter(([he]) => he.endsWith(DEMO_SUFFIX))
  .flatMap(([he, en]): [string, string][] => [
    [he, en],
    [he.slice(0, -DEMO_SUFFIX.length), en.replace(/ \(demo\)$/, '')],
  ])
  .sort(([a], [b]) => b.length - a.length)

const HEBREW = /[֐-׿]/

export function dataText(value: string): string {
  const exact = DATA_EN[value]
  if (exact) return exact
  const court = COURT_NUMBER.exec(value)
  if (court) return `Court ${court[1]}`
  if (!HEBREW.test(value)) return value
  let text = value
  for (const [he, en] of DEMO_NAMES) text = text.split(he).join(en)
  return text.replace(/מגרש\s*(\d+)/g, 'Court $1')
}

/** Deep-copies a parsed JSON value, translating known Hebrew data strings. A no-op in Hebrew. */
export function localizeData<T>(value: T): T {
  if (getLang() === 'he') return value
  return walk(value) as T
}

/** What people typed about a booking. Kept as it is, because moving a booking sends its notes back. See `seedText`. */
const TYPED_FIELDS = new Set(['notes', 'cancellationReason'])

/** For showing typed text: only the demo's own sentences have English. */
export const seedText = (value: string): string => (getLang() === 'he' ? value : (DATA_EN[value] ?? value))

function walk(value: unknown): unknown {
  if (typeof value === 'string') return dataText(value)
  if (Array.isArray(value)) return value.map(walk)
  if (value !== null && typeof value === 'object') {
    const out: Record<string, unknown> = {}
    for (const [key, inner] of Object.entries(value)) out[key] = TYPED_FIELDS.has(key) ? inner : walk(inner)
    return out
  }
  return value
}
