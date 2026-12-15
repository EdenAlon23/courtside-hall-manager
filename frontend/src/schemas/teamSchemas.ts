import { z } from 'zod'
import { normalizeIsraeliPhone } from '../utils/phone'

const optionalText = (max: number) => z.string().trim().max(max, `עד ${max} תווים`)
const phone = z
  .string()
  .trim()
  .refine((value) => normalizeIsraeliPhone(value) !== null, 'מספר טלפון ישראלי לא תקין')
const optionalPhone = z
  .string()
  .trim()
  .refine((value) => value === '' || normalizeIsraeliPhone(value) !== null, 'מספר טלפון ישראלי לא תקין')
const jersey = z.union([z.literal(''), z.coerce.number<string | number>().int('מספר שלם').min(0, '0–99').max(99, '0–99')])

export const teamSchema = z.object({
  name: z.string().trim().min(2, 'לפחות 2 תווים').max(80, 'עד 80 תווים'),
  ageGroup: optionalText(30),
  color: z.string().regex(/^#[0-9A-Fa-f]{6}$/, 'צבע לא תקין'),
  isActive: z.boolean(),
  coachUserId: z.string(),
})

export type TeamFormInput = z.input<typeof teamSchema>
export type TeamForm = z.output<typeof teamSchema>

/** Mirrors the server validator (RosterService): name + phone required, guardian phone optional, jersey 0–99. */
export const playerSchema = z.object({
  fullName: z.string().trim().min(2, 'נא להזין שם מלא').max(100, 'עד 100 תווים'),
  phone,
  email: z.union([z.literal(''), z.email('כתובת אימייל לא תקינה').max(200)]),
  birthDate: z.union([z.literal(''), z.iso.date('תאריך לא תקין')]),
  guardianName: optionalText(100),
  guardianPhone: optionalPhone,
  consentMessaging: z.boolean(),
  jerseyNumber: jersey,
  role: z.enum(['Player', 'Captain']),
})

export type PlayerFormInput = z.input<typeof playerSchema>
export type PlayerForm = z.output<typeof playerSchema>

export const eventSchema = z.object({
  type: z.enum(['Practice', 'Game', 'Other']),
  title: z.string().trim().min(2, 'לפחות 2 תווים').max(100, 'עד 100 תווים'),
  date: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'נא לבחור תאריך'),
  startTime: z.string().regex(/^\d{2}:\d{2}$/, 'נא לבחור שעה'),
  durationMinutes: z.coerce.number<string | number>().int().min(15, 'לפחות 15 דקות').max(600, 'עד 10 שעות'),
  location: optionalText(200),
})

export type EventFormInput = z.input<typeof eventSchema>
export type EventForm = z.output<typeof eventSchema>

export const messageSchema = z
  .object({
    subject: optionalText(120),
    body: z.string().trim().min(1, 'נא לכתוב הודעה').max(1000, 'עד 1000 תווים'),
    channels: z.array(z.enum(['InApp', 'Sms', 'WhatsApp', 'Email'])).min(1, 'נא לבחור לפחות ערוץ אחד'),
    audience: z.enum(['team', 'selected']),
    playerIds: z.array(z.string()),
  })
  .refine((m) => m.audience === 'team' || m.playerIds.length > 0, { path: ['playerIds'], message: 'נא לבחור לפחות שחקן אחד' })

export type MessageFormInput = z.input<typeof messageSchema>
export type MessageForm = z.output<typeof messageSchema>
