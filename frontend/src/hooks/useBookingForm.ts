import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import type { BookingAlternative } from '../models/booking'
import { bookingSchema, type BookingForm, type BookingFormInput } from '../schemas/bookingSchemas'
import { dateOf, minutesBetween, timeOf } from '../utils/hallTime'

/** The form behind both "book a court" and "move a booking": court, date, start, length and area. */
export function useBookingForm(defaultValues: BookingFormInput) {
  const form = useForm<BookingFormInput, unknown, BookingForm>({ resolver: zodResolver(bookingSchema), defaultValues })
  const [courtId, date, startTime, durationMinutes, area, teamId] = useWatch({
    control: form.control,
    name: ['courtId', 'date', 'startTime', 'durationMinutes', 'area', 'teamId'],
  })

  /** Fills the form with a free alternative the server offered after a conflict. */
  const applyAlternative = (alternative: BookingAlternative) => {
    form.setValue('courtId', alternative.courtId)
    form.setValue('area', alternative.area ?? 'Full')
    form.setValue('date', dateOf(alternative.startLocal))
    form.setValue('startTime', timeOf(alternative.startLocal))
    form.setValue('durationMinutes', minutesBetween(timeOf(alternative.startLocal), timeOf(alternative.endLocal)))
  }

  return { form, values: { courtId, date, startTime, durationMinutes: Number(durationMinutes), area, teamId }, applyAlternative }
}

export type BookingFormState = ReturnType<typeof useBookingForm>
