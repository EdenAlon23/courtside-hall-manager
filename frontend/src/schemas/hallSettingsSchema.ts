import { z } from 'zod'
import { t } from '../i18n'

const time = z.string().regex(/^\d{2}:\d{2}$/, t('נא לבחור שעה'))
const optionalTime = z.union([z.literal(''), time])

/** Client-side mirror of UpdateHallSettingsRequestValidator; the server checks the same rules again. */
export const hallSettingsSchema = z
  .object({
    name: z.string().trim().min(1, t('נא להזין שם')).max(100),
    address: z.string().trim().max(200, t('עד 200 תווים')),
    openTime: time,
    closeTime: time,
    slotMinutes: z.coerce.number<string | number>().refine((m) => [15, 30, 60].includes(m), t('יחידת זמן: 15, 30 או 60 דקות')),
    minBookingMinutes: z.coerce.number<string | number>().int().min(15).max(600),
    cancellationHours: z.coerce.number<string | number>().int().min(0, t('לא שלילי')).max(168, t('עד שבוע')),
    requiresApproval: z.boolean(),
    peakStart: optionalTime,
    peakEnd: optionalTime,
  })
  .refine((s) => s.closeTime > s.openTime, { path: ['closeTime'], message: t('שעת הסגירה חייבת להיות אחרי הפתיחה') })
  .refine((s) => s.minBookingMinutes % s.slotMinutes === 0, {
    path: ['minBookingMinutes'],
    message: t('ההזמנה המינימלית חייבת להיות כפולה של יחידת הזמן'),
  })
  .refine((s) => s.peakStart === '' || (s.peakEnd !== '' && s.peakEnd > s.peakStart), {
    path: ['peakEnd'],
    message: t('סוף שעות השיא חייב להיות אחרי ההתחלה'),
  })

export type HallSettingsFormInput = z.input<typeof hallSettingsSchema>
export type HallSettingsForm = z.output<typeof hallSettingsSchema>
