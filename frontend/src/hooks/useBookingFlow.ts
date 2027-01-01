import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import type { Availability, Booking, CreateBookingRequest, IsoDate } from '../models/booking'
import { draftFromLink, firstFreeDraft, type BookingDraft, type BookingLink } from '../utils/bookingDraft'
import { describeCreated } from '../utils/bookingLabels'
import { addDays, todayInHall } from '../utils/hallTime'
import { availabilityQuery, useCreateBooking } from './useBookings'

/** From "what to book" to "booked": the open form, saving it and the confirmation. Shared by every page that can book. */
export function useBookingFlow() {
  const queryClient = useQueryClient()
  const create = useCreateBooking()
  const [draft, setDraft] = useState<BookingDraft | null>(null)
  const [isFinding, setFinding] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)

  const loadDay = (date: IsoDate): Promise<Availability> => queryClient.fetchQuery({ ...availabilityQuery(date), staleTime: 30_000 })

  const open = (next: BookingDraft) => {
    create.reset()
    setNotice(null)
    setDraft(next)
  }

  /** The form always opens, also when availability does not load: the server has the last word anyway. */
  const openFound = async (find: () => Promise<BookingDraft | null>, fallback: BookingDraft) => {
    setFinding(true)
    try {
      open((await find().catch(() => null)) ?? fallback)
    } finally {
      setFinding(false)
    }
  }

  /** On the first free time of `date`, or of the day after when nothing is left. A day in the past counts as today. */
  const openFirstFree = (date: IsoDate, courtId: string | null) => {
    const today = todayInHall()
    const first = date > today ? date : today
    const next = addDays(first, 1)
    return openFound(
      async () => firstFreeDraft(await loadDay(first), courtId) ?? firstFreeDraft(await loadDay(next), courtId),
      { courtId: courtId ?? '', date: first, startTime: '' },
    )
  }

  /** On the booking carried in the address. An hour outside the hall's grid opens nothing. */
  const openLink = async (link: BookingLink, date: IsoDate, courtId: string | null) => {
    if (link.book === 'new') return openFirstFree(date, courtId)
    const day = await loadDay(date).catch(() => null)
    const found = day
      ? draftFromLink(day, link, courtId)
      : { courtId: courtId ?? '', date, startTime: link.book, durationMinutes: link.minutes ?? undefined, area: link.area ?? undefined }
    if (found) open(found)
  }

  return {
    draft,
    error: create.error,
    isSaving: create.isPending,
    isFinding,
    notice,
    setNotice,
    open,
    openFirstFree,
    openLink,
    close: () => setDraft(null),
    submit: (request: CreateBookingRequest, onCreated?: (booking: Booking) => void) =>
      create.mutate(request, {
        onSuccess: (booking) => {
          setDraft(null)
          setNotice(describeCreated(booking))
          onCreated?.(booking)
        },
      }),
  }
}

export type BookingFlow = ReturnType<typeof useBookingFlow>
