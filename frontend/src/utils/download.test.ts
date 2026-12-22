import { describe, expect, it } from 'vitest'
import { toCsv } from './download'

describe('toCsv', () => {
  it('joins rows with CRLF and columns with commas', () => {
    expect(toCsv([['a', 'b'], ['c', 'd']])).toBe('a,b\r\nc,d')
  })

  it('quotes a field that holds a comma, a quote or a line break, doubling any quote inside', () => {
    expect(toCsv([['יש, פסיק', 'בלי']])).toBe('"יש, פסיק",בלי')
    expect(toCsv([['אומר "שלום"']])).toBe('"אומר ""שלום"""')
    expect(toCsv([['שורה\nשנייה']])).toBe('"שורה\nשנייה"')
  })

  it('leaves a plain field unquoted', () => {
    expect(toCsv([['050-123-4567']])).toBe('050-123-4567')
  })
})
