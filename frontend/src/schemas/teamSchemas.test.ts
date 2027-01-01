import { describe, expect, it } from 'vitest'
import { messageSchema, playerSchema, teamSchema } from './teamSchemas'

const validPlayer = {
  fullName: 'שחקן בדיקה',
  phone: '050-123-4567',
  email: '',
  birthDate: '',
  guardianName: '',
  guardianPhone: '',
  consentMessaging: true,
  consentGivenBy: 'Guardian' as const,
  privacyNoticeGiven: true,
  jerseyNumber: '',
  role: 'Player' as const,
}

describe('team schemas', () => {
  it('accepts a minimal player and coerces the jersey number', () => {
    expect(playerSchema.safeParse(validPlayer).success).toBe(true)
    const parsed = playerSchema.parse({ ...validPlayer, jerseyNumber: '7' })
    expect(parsed.jerseyNumber).toBe(7)
  })

  it('rejects a bad phone, a bad guardian phone and an out-of-range jersey', () => {
    expect(playerSchema.safeParse({ ...validPlayer, phone: '12345' }).success).toBe(false)
    expect(playerSchema.safeParse({ ...validPlayer, guardianPhone: '999' }).success).toBe(false)
    expect(playerSchema.safeParse({ ...validPlayer, jerseyNumber: '100' }).success).toBe(false)
  })

  it.each(['+97250***4567', '+97235***1234'])('rejects the masked phone %s, so it is never saved over the real one', (phone) => {
    expect(playerSchema.safeParse({ ...validPlayer, phone }).success).toBe(false)
  })

  it('requires a hex team color', () => {
    const team = { name: 'הפועל', ageGroup: '', color: '#F97316', isActive: true, coachUserId: '' }
    expect(teamSchema.safeParse(team).success).toBe(true)
    expect(teamSchema.safeParse({ ...team, color: 'orange' }).success).toBe(false)
  })

  it('needs a channel, and players when sending to a subset', () => {
    const message = { subject: '', body: 'אימון מחר', channels: ['InApp'] as const, audience: 'team' as const, playerIds: [] }
    expect(messageSchema.safeParse({ ...message, channels: [...message.channels] }).success).toBe(true)
    expect(messageSchema.safeParse({ ...message, channels: [] }).success).toBe(false)
    expect(messageSchema.safeParse({ ...message, channels: ['Sms'], audience: 'selected' }).success).toBe(false)
  })
})
