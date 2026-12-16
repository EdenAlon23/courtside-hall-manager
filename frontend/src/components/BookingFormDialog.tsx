import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import type { Court } from '../models/court'
import type { BookingAlternative, CourtArea, CourtAvailability, CreateBookingRequest, IsoDate, TeamSummary } from '../models/booking'
import { bookingSchema, type BookingForm, type BookingFormInput } from '../schemas/bookingSchemas'
import { getBookingAlternatives } from '../utils/bookingConflict'
import { dateOf, formatDuration, minutesBetween, timeOf, timeRangeOf, toLocalDateTime } from '../utils/hallTime'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { courtWithArea } from '../utils/bookingLabels'
import { CourtAreaPicker } from './CourtAreaPicker'
import { takenAreasAt } from '../utils/courtAreas'
import { t } from '../i18n'

export interface BookingDraft {
  courtId: string
  date: IsoDate
  startTime: string
  /** Set when the draft comes from the AI proposal; undefined means "use the form defaults". */
  durationMinutes?: number | undefined
  teamId?: string | null | undefined
  area?: CourtArea | undefined
}

interface BookingFormDialogProps {
  draft: BookingDraft
  courts: Court[]
  teams: TeamSummary[]
  startTimes: string[]
  durations: number[]
  /** Availability of the day on screen; used to grey out halves that are already taken. */
  availability?: { date: IsoDate; courts: CourtAvailability[] } | undefined
  isSaving: boolean
  error: unknown
  onSubmit: (request: CreateBookingRequest) => void
  onClose: () => void
}

/**
 * Create-booking form. When the server answers 409 it also returns free alternatives;
 * they are shown as one-tap buttons that fill the form and resubmit (demo scenario step 4).
 */
export function BookingFormDialog({
  draft,
  courts,
  teams,
  startTimes,
  durations,
  availability,
  isSaving,
  error,
  onSubmit,
  onClose,
}: BookingFormDialogProps) {
  const { register, handleSubmit, setValue, control, formState } = useForm<BookingFormInput, unknown, BookingForm>({
    resolver: zodResolver(bookingSchema),
    defaultValues: {
      courtId: draft.courtId,
      teamId: draft.teamId !== undefined ? (draft.teamId ?? '') : (teams[0]?.id ?? ''),
      date: draft.date,
      startTime: draft.startTime,
      durationMinutes:
        draft.durationMinutes && durations.includes(draft.durationMinutes)
          ? draft.durationMinutes
          : durations.includes(120)
            ? 120
            : (durations[0] ?? 60),
      notes: '',
      createTeamEvent: true,
      area: draft.area ?? 'Full',
    },
  })
  const [teamId, courtId, date, startTime, durationMinutes, area] = useWatch({
    control,
    name: ['teamId', 'courtId', 'date', 'startTime', 'durationMinutes', 'area'],
  })
  const selectedCourt = courts.find((c) => c.id === courtId)
  const allowsHalf = selectedCourt?.allowsHalfBooking ?? false
  const takenAreas =
    availability && availability.date === date
      ? takenAreasAt(
          availability.courts.find((c) => c.courtId === courtId),
          date,
          startTime,
          Number(durationMinutes),
        )
      : []

  const submit = (values: BookingForm) =>
    onSubmit({
      courtId: values.courtId,
      teamId: values.teamId || null,
      startLocal: toLocalDateTime(values.date, values.startTime),
      durationMinutes: values.durationMinutes,
      notes: values.notes.trim() || null,
      createTeamEvent: Boolean(values.teamId) && values.createTeamEvent,
      area: allowsHalf ? values.area : 'Full',
    })

  const alternatives = getBookingAlternatives(error)

  const pickAlternative = (alternative: BookingAlternative) => {
    setValue('courtId', alternative.courtId)
    setValue('area', alternative.area ?? 'Full')
    setValue('date', dateOf(alternative.startLocal))
    setValue('startTime', timeOf(alternative.startLocal))
    setValue('durationMinutes', minutesBetween(timeOf(alternative.startLocal), timeOf(alternative.endLocal)))
    void handleSubmit(submit)()
  }

  return (
    <Modal title={t('הזמנת מגרש')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        {alternatives ? (
          <div role="alert" className="space-y-2 rounded-xl bg-amber-50 p-4 text-sm text-amber-950 ring-1 ring-amber-200">
            <p className="font-semibold">{t('המגרש תפוס בשעות שנבחרו.')}</p>
            {alternatives.length > 0 ? (
              <>
                <p>{t('אפשר לבחור חלופה פנויה:')}</p>
                <ul className="flex flex-wrap gap-2">
                  {alternatives.map((alt) => (
                    <li key={`${alt.courtId}-${alt.startLocal}`}>
                      <Button variant="secondary" className="min-h-9 px-3 py-1 text-sm" onClick={() => pickAlternative(alt)}>
                        {courtWithArea(alt.courtName, alt.area)} · {timeRangeOf(alt.startLocal, alt.endLocal)}
                      </Button>
                    </li>
                  ))}
                </ul>
              </>
            ) : (
              <p>{t('אין חלופה פנויה באותו יום. נסו תאריך אחר.')}</p>
            )}
          </div>
        ) : (
          <FormAlert error={error} />
        )}

        <SelectField
          label={t('מגרש')}
          options={courts.map((c) => ({ value: c.id, label: c.name }))}
          error={formState.errors.courtId?.message}
          {...register('courtId')}
        />
        <SelectField
          label={t('קבוצה')}
          options={[...teams.map((t) => ({ value: t.id, label: t.name })), { value: '', label: t('הזמנה פרטית (בלי קבוצה)') }]}
          {...register('teamId')}
        />
        <div className="grid grid-cols-2 gap-3">
          <FormField label={t('תאריך')} type="date" error={formState.errors.date?.message} {...register('date')} />
          <SelectField
            label={t('שעת התחלה')}
            options={startTimes.map((t) => ({ value: t, label: t }))}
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
          value={allowsHalf ? area : 'Full'}
          onChange={(next) => setValue('area', next)}
          allowsHalf={allowsHalf}
          takenAreas={takenAreas}
        />
        <FormField label={t('הערות')} maxLength={500} error={formState.errors.notes?.message} {...register('notes')} />
        {teamId ? (
          <label className="flex items-start gap-2 text-sm">
            <input type="checkbox" className="mt-0.5 size-5 accent-brand-600" {...register('createTeamEvent')} />
            <span>
              {t('צור אימון לקבוצה')}
              <span className="block text-xs text-slate-500">{t('השחקנים יראו את האימון בלו״ז שלהם ויוכלו לאשר הגעה.')}</span>
            </span>
          </label>
        ) : null}
        <p className="text-xs text-slate-500">{t('המחיר מחושב בשרת לפי תעריף המגרש ושעות השיא.')}</p>
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('הזמנה')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
