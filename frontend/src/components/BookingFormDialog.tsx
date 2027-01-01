import { useEffect, useRef } from 'react'
import { useBookingForm } from '../hooks/useBookingForm'
import { useAvailability } from '../hooks/useBookings'
import type { BookingAlternative, CreateBookingRequest, TeamSummary } from '../models/booking'
import type { Court } from '../models/court'
import { bookingSchema, type BookingForm } from '../schemas/bookingSchemas'
import { draftPath, type BookingDraft } from '../utils/bookingDraft'
import { isIsoDate, toLocalDateTime } from '../utils/hallTime'
import { BookingPrice } from './booking/BookingPrice'
import { BookingErrorAlert } from './BookingErrorAlert'
import { BookingSlotFields } from './BookingSlotFields'
import { Button } from './Button'
import { FormField } from './FormField'
import { DialogFooter, Modal } from './Modal'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface BookingFormDialogProps {
  draft: BookingDraft
  courts: Court[]
  /** Null for a player, who books only privately: no team field and no team practice. */
  teams: TeamSummary[] | null
  startTimes: string[]
  durations: number[]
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
  isSaving,
  error,
  onSubmit,
  onClose,
}: BookingFormDialogProps) {
  const state = useBookingForm({
    courtId: draft.courtId || (courts[0]?.id ?? ''),
    teamId: !teams ? '' : draft.teamId !== undefined ? (draft.teamId ?? '') : (teams[0]?.id ?? ''),
    date: draft.date,
    startTime: draft.startTime || (startTimes.find((time) => time >= '18:00') ?? startTimes[0] ?? ''),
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
  const { date } = state.values
  // A hint of what is taken on the form's own day, which may not be the day on the page.
  const availability = useAvailability(date, isIsoDate(date))

  const toRequest = (values: BookingForm): CreateBookingRequest => ({
      courtId: values.courtId,
      teamId: values.teamId || null,
      startLocal: toLocalDateTime(values.date, values.startTime),
      durationMinutes: values.durationMinutes,
      notes: values.notes.trim() || null,
      createTeamEvent: Boolean(values.teamId) && values.createTeamEvent,
      area: courts.find((c) => c.id === values.courtId)?.allowsHalfBooking ? values.area : 'Full',
  })
  const submit = (values: BookingForm) => onSubmit(toRequest(values))

  // Without the notes and the practice: they do not change the price, and every letter typed would ask again.
  const forPreview = bookingSchema.safeParse({ ...state.values, notes: '', createTeamEvent: false })
  const previewRequest = forPreview.success && isIsoDate(date) ? toRequest(forPreview.data) : null

  // The button that sends is always on the screen, the message above the form may not be.
  const errorRef = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (error) errorRef.current?.scrollIntoView({ block: 'center' })
  }, [error])

  const pickAlternative = (alternative: BookingAlternative) => {
    state.applyAlternative(alternative)
    if (!isSaving) void handleSubmit(submit)()
  }

  return (
    <Modal title={t('הזמנת מגרש')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <div ref={errorRef} className="empty:hidden">
          <BookingErrorAlert error={error} loginFrom={draftPath(state.values)} onPickAlternative={pickAlternative} />
        </div>
        <BookingSlotFields state={state} courts={courts} startTimes={startTimes} durations={durations} availability={availability.data}>
          {teams ? (
            <SelectField
              label={t('קבוצה')}
              options={[...teams.map((team) => ({ value: team.id, label: team.name })), { value: '', label: t('הזמנה פרטית (בלי קבוצה)') }]}
              {...register('teamId')}
            />
          ) : null}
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
        <DialogFooter>
          <BookingPrice request={previewRequest} hidesTaken={isSaving || Boolean(error)} />
          <Button variant="ghost" className="ms-auto" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('הזמנה')}
          </Button>
        </DialogFooter>
      </form>
    </Modal>
  )
}
