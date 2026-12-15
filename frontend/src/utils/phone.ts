/**
 * Phone helpers for numbers the server already normalized to E.164 (e.g. "+972501234567").
 * Normalization itself is the server's job (PhoneNumbers.NormalizeIsraeli); the client only formats and links.
 */

/**
 * Client-side mirror of the server's PhoneNumbers.NormalizeIsraeli, so the form and the API agree on what is valid:
 * drop non-digits, drop the 972 country code or the 0 trunk prefix, then expect 9 (mobile) or 8 (landline) digits.
 */
export function normalizeIsraeliPhone(input: string): string | null {
  let digits = input.replace(/\D/g, '')
  if (digits.startsWith('972')) digits = digits.slice(3)
  else if (digits.startsWith('0')) digits = digits.slice(1)
  return (digits.length === 8 || digits.length === 9) && !digits.startsWith('0') ? `+972${digits}` : null
}

/** "+972501234567" -> "050-123-4567" for display. Unknown shapes are returned unchanged. */
export function formatPhone(e164: string): string {
  const match = /^\+972(5\d|7\d|[23489])(\d{3})(\d{4})$/.exec(e164)
  return match ? `0${match[1]}-${match[2]}-${match[3]}` : e164
}

export const telHref = (e164: string): string => `tel:${e164}`

/** wa.me wants the international number without "+" (opens WhatsApp chat; nothing is sent automatically). */
export const whatsAppHref = (e164: string): string => `https://wa.me/${e164.replace(/^\+/, '')}`
