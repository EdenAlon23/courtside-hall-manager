import { describe, expect, it } from 'vitest'
import { formatPhone, normalizeIsraeliPhone, telHref, whatsAppHref } from './phone'

describe('phone helpers', () => {
  it('formats Israeli E.164 numbers for display', () => {
    expect(formatPhone('+972501234567')).toBe('050-123-4567')
    expect(formatPhone('+97231234567')).toBe('03-123-4567')
    expect(formatPhone('+15551234567')).toBe('+15551234567')
  })

  it('normalizes like the server', () => {
    expect(normalizeIsraeliPhone('050-123-4567')).toBe('+972501234567')
    expect(normalizeIsraeliPhone('+972 50 123 4567')).toBe('+972501234567')
  })

  it('builds tel: and wa.me links', () => {
    expect(telHref('+972501234567')).toBe('tel:+972501234567')
    expect(whatsAppHref('+972501234567')).toBe('https://wa.me/972501234567')
  })

  it.each(['050-123-4567', '0501234567', '+972501234567', '03-123-4567', '077 123 4567'])('accepts %s', (phone) => {
    expect(normalizeIsraeliPhone(phone)).toMatch(/^\+972\d{8,9}$/)
  })

  it.each(['12345', '050-123-4567-89', '+1 555 123 4567', 'abc'])('rejects %s', (phone) => {
    expect(normalizeIsraeliPhone(phone)).toBeNull()
  })
})
