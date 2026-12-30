import { useBookingForm } from '../hooks/useBookingForm'
import type { BookingAlternative, CourtArea, CourtAvailability, CreateBookingRequest, IsoDate, TeamSummary } from '../models/booking'
import type { Court } from '../models/court'
import type { BookingForm } from '../schemas/bookingSchemas'
import { toLocalDateTime } from '../utils/hallTime'
import { BookingErrorAlert } from './BookingErrorAlert'
import { BookingSlotFields, PriceNote } from './BookingSlotFields'
import { Button } from './Button'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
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
  const state = useBookingForm({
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
  })
  const { register, handleSubmit, formState } = state.form

  const submit = (values: BookingForm) =>
    onSubmit({
      courtId: values.courtId,
      teamId: values.teamId || null,
      startLocal: toLocalDateTime(values.date, values.startTime),
      durationMinutes: values.durationMinutes,
      notes: values.notes.trim() || null,
      createTeamEvent: Boolean(values.teamId) && values.createTeamEvent,
      area: courts.find((c) => c.id === values.courtId)?.allowsHalfBooking ? values.area : 'Full',
    })

  const pickAlternative = (alternative: BookingAlternative) => {
    state.applyAlternative(alternative)
    if (!isSaving) void handleSubmit(submit)()
  }

  return (
    <Modal title={t('הזמנת מגרש')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <BookingErrorAlert error={error} onPickAlternative={pickAlternative} />
        <BookingSlotFields state={state} courts={courts} startTimes={startTimes} durations={durations} availability={availability}>
          <SelectField
            label={t('קבוצה')}
            options={[...teams.map((team) => ({ value: team.id, label: team.name })), { value: '', label: t('הזמנה פרטית (בלי קבוצה)') }]}
            {...register('teamId')}
          />
        </BookingSlotFields>
        <FormField label={t('הערות')} maxLength={500} error={formState.errors.notes?.message} {...register('notes')} />
        {state.values.teamId ? (
          <label className="flex items-start gap-2 text-sm">
            <input type="checkbox" className="mt-0.5 size-5 accent-brand-600" {...register('createTeamEvent')} />
            <span>
              {t('צור אימון לקבוצה')}
              <span className="block text-xs text-slate-500">{t('השחקנים יראו את האימון בלו״ז שלהם ויוכלו לאשר הגעה.')}</span>
            </span>
          </label>
        ) : null}
        <PriceNote />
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
