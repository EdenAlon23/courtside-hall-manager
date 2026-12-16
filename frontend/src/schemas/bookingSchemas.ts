import { z } from 'zod'

const isoDate = z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'נא לבחור תאריך')
const time = z.string().regex(/^\d{2}:\d{2}$/, 'נא לבחור שעה')
export const courtAreaSchema = z.enum(['Full', 'HalfA', 'HalfB'])
const duration = z.coerce.number<string | number>().int().min(30, 'משך מינימלי 30 דקות').max(480, 'משך מקסימלי 8 שעות')

/** Client-side mirror of the server's shape rules. Hours, grid and overlap are still decided by the server (BR-01/02). */
export const bookingSchema = z.object({
  courtId: z.string().min(1, 'נא לבחור מגרש'),
  teamId: z.string(),
  date: isoDate,
  startTime: time,
  durationMinutes: duration,
  notes: z.string().max(500, 'עד 500 תווים'),
  createTeamEvent: z.boolean(),
  area: courtAreaSchema,
})

export type BookingFormInput = z.input<typeof bookingSchema>
export type BookingForm = z.output<typeof bookingSchema>

export const seriesSchema = z
  .object({
    courtId: z.string().min(1, 'נא לבחור מגרש'),
    teamId: z.string(),
    startTime: time,
    durationMinutes: duration,
    fromDate: isoDate,
    toDate: isoDate,
    notes: z.string().max(500),
    area: courtAreaSchema,
  })
  .refine((s) => s.toDate >= s.fromDate, { path: ['toDate'], message: 'תאריך הסיום חייב להיות אחרי תאריך ההתחלה' })

export type SeriesFormInput = z.input<typeof seriesSchema>
export type SeriesForm = z.output<typeof seriesSchema>

export const paymentSchema = z.object({
  amount: z.coerce.number<string | number>().positive('הסכום חייב להיות חיובי').max(100_000),
  method: z.enum(['Cash', 'Transfer', 'Bit', 'Card']),
  reference: z.string().max(100, 'עד 100 תווים'),
})

export type PaymentFormInput = z.input<typeof paymentSchema>
export type PaymentForm = z.output<typeof paymentSchema>
