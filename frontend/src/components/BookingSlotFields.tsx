import type { ReactNode } from 'react'
import type { BookingFormState } from '../hooks/useBookingForm'
import type { CourtAvailability, IsoDate } from '../models/booking'
import type { Court } from '../models/court'
import { startTimeMark, takenAreasAt } from '../utils/courtAreas'
import { formatDuration } from '../utils/hallTime'
import { CourtAreaPicker } from './CourtAreaPicker'
import { FormField } from './FormField'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface BookingSlotFieldsProps {
  state: BookingFormState
  courts: Pick<Court, 'id' | 'name' | 'allowsHalfBooking'>[]
  startTimes: string[]
  durations: number[]
  /** Availability of one day; marks what is taken while the form is on that date. A hint: the server decides. */
  availability?: { date: IsoDate; courts: CourtAvailability[] } | undefined
  /** Extra fields shown right after the court. */
  children?: ReactNode
}

/** Where and when: the fields shared by booking a court and moving a booking. */
export function BookingSlotFields({ state, courts, startTimes, durations, availability, children }: BookingSlotFieldsProps) {
  const { form, values } = state
  const { register, setValue, formState } = form
  const { courtId, date, startTime, durationMinutes } = values
  const allowsHalf = courts.find((c) => c.id === courtId)?.allowsHalfBooking ?? false
  const area = allowsHalf ? values.area : 'Full'
  const court = availability?.date === date ? availability.courts.find((c) => c.courtId === courtId) : undefined

  const startLabel = (time: string) => {
    const mark = startTimeMark(court, date, time, durationMinutes, area)
    if (mark === 'taken') return t('{time} · תפוס', { time })
    if (mark === 'unavailable') return t('{time} · לא זמין', { time })
    return time
  }

  return (
    <>
      <SelectField
        label={t('מגרש')}
        options={courts.map((c) => ({ value: c.id, label: c.name }))}
        error={formState.errors.courtId?.message}
        {...register('courtId')}
      />
      {children}
      <div className="grid grid-cols-2 gap-3">
        <FormField label={t('תאריך')} type="date" error={formState.errors.date?.message} {...register('date')} />
        <SelectField
          label={t('שעת התחלה')}
          options={startTimes.map((time) => ({ value: time, label: startLabel(time) }))}
          error={formState.errors.startTime?.message}
          {...register('startTime')}
        />
      </div>
      <SelectField
        label={t('משך')}
        options={durations.map((d) => ({ value: String(d), label: formatDuration(d) }))}
        error={formState.errors.durationMinutes?.message}
        {...register('durationMinutes')}
      />
      <CourtAreaPicker
        value={area}
        onChange={(next) => setValue('area', next)}
        allowsHalf={allowsHalf}
        takenAreas={takenAreasAt(court, date, startTime, durationMinutes)}
      />
    </>
  )
}

/** Shown under both forms: only the server knows the final price. */
export function PriceNote() {
  return <p className="text-xs text-slate-500">{t('המחיר מחושב בשרת לפי תעריף המגרש ושעות השיא.')}</p>
}
