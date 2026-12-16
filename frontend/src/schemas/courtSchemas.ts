import { z } from 'zod'
import { t } from '../i18n'

export const courtSchema = z
  .object({
    name: z.string().trim().min(1, t('נא להזין שם')).max(60),
    description: z.string().max(300).optional(),
    hourlyRate: z.coerce.number<string | number>().positive(t('התעריף חייב להיות חיובי')).max(10_000),
    peakHourlyRate: z.union([z.literal(''), z.coerce.number<string | number>().positive().max(10_000)]).optional(),
    isActive: z.boolean(),
    allowsHalfBooking: z.boolean(),
    sortOrder: z.coerce.number<string | number>().int().min(0).max(1000),
  })
  .refine((c) => c.peakHourlyRate === undefined || c.peakHourlyRate === '' || c.peakHourlyRate >= c.hourlyRate, {
    path: ['peakHourlyRate'],
    message: t('תעריף שיא חייב להיות לפחות כמו התעריף הרגיל'),
  })

export type CourtFormInput = z.input<typeof courtSchema>
export type CourtForm = z.output<typeof courtSchema>
