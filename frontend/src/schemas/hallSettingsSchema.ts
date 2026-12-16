import { z } from 'zod'

const time = z.string().regex(/^\d{2}:\d{2}$/, 'נא לבחור שעה')
const optionalTime = z.union([z.literal(''), time])

/** Client-side mirror of UpdateHallSettingsRequestValidator; the server checks the same rules again. */
export const hallSettingsSchema = z
  .object({
    name: z.string().trim().min(1, 'נא להזין שם').max(100),
    address: z.string().trim().max(200, 'עד 200 תווים'),
    openTime: time,
    closeTime: time,
    slotMinutes: z.coerce.number<string | number>().refine((m) => [15, 30, 60].includes(m), 'יחידת זמן: 15, 30 או 60 דקות'),
    minBookingMinutes: z.coerce.number<string | number>().int().min(15).max(600),
    cancellationHours: z.coerce.number<string | number>().int().min(0, 'לא שלילי').max(168, 'עד שבוע'),
    requiresApproval: z.boolean(),
    peakStart: optionalTime,
    peakEnd: optionalTime,
  })
  .refine((s) => s.closeTime > s.openTime, { path: ['closeTime'], message: 'שעת הסגירה חייבת להיות אחרי הפתיחה' })
  .refine((s) => s.minBookingMinutes % s.slotMinutes === 0, {
    path: ['minBookingMinutes'],
    message: 'ההזמנה המינימלית חייבת להיות כפולה של יחידת הזמן',
  })
  .refine((s) => s.peakStart === '' || (s.peakEnd !== '' && s.peakEnd > s.peakStart), {
    path: ['peakEnd'],
    message: 'סוף שעות השיא חייב להיות אחרי ההתחלה',
  })

export type HallSettingsFormInput = z.input<typeof hallSettingsSchema>
export type HallSettingsForm = z.output<typeof hallSettingsSchema>
