import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import type { TeamEvent, UpsertTeamEventRequest } from '../models/team'
import { eventSchema, type EventForm, type EventFormInput } from '../schemas/teamSchemas'
import { addDays, dateOf, minutesBetween, timeOf, todayInHall, toLocalDateTime } from '../utils/hallTime'
import { EVENT_TYPE_LABELS } from '../utils/teamLabels'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface EventFormDialogProps {
  event: TeamEvent | null
  isSaving: boolean
  error: unknown
  onSave: (request: UpsertTeamEventRequest) => void
  onClose: () => void
}

const DURATIONS = [60, 90, 120, 150, 180]

/** Games and other events (practices usually come from a court booking with "create team event"). */
export function EventFormDialog({ event, isSaving, error, onSave, onClose }: EventFormDialogProps) {
  const { register, handleSubmit, formState } = useForm<EventFormInput, unknown, EventForm>({
    resolver: zodResolver(eventSchema),
    defaultValues: {
      type: event?.type ?? 'Game',
      title: event?.title ?? '',
      date: event ? dateOf(event.startLocal) : addDays(todayInHall(), 1),
      startTime: event ? timeOf(event.startLocal) : '18:00',
      durationMinutes: event ? minutesBetween(timeOf(event.startLocal), timeOf(event.endLocal)) : 90,
      location: event?.location ?? '',
    },
  })

  const submit = (values: EventForm) =>
    onSave({
      type: values.type,
      title: values.title,
      startLocal: toLocalDateTime(values.date, values.startTime),
      durationMinutes: values.durationMinutes,
      location: values.location || null,
    })

  return (
    <Modal title={event ? t('עריכת אירוע') : t('אירוע חדש')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <FormAlert error={error} />
        <div className="grid grid-cols-2 gap-3">
          <SelectField
            label={t('סוג')}
            options={Object.entries(EVENT_TYPE_LABELS).map(([value, label]) => ({ value, label }))}
            {...register('type')}
          />
          <SelectField
            label={t('משך')}
            options={DURATIONS.map((m) => ({ value: String(m), label: t('{count} דק׳', { count: m }) }))}
            error={formState.errors.durationMinutes?.message}
            {...register('durationMinutes')}
          />
        </div>
        <FormField label={t('כותרת')} placeholder={t('למשל: משחק ליגה נגד מכבי')} error={formState.errors.title?.message} {...register('title')} />
        <div className="grid grid-cols-2 gap-3">
          <FormField label={t('תאריך')} type="date" error={formState.errors.date?.message} {...register('date')} />
          <FormField label={t('שעה')} type="time" step={900} error={formState.errors.startTime?.message} {...register('startTime')} />
        </div>
        <FormField
          label={t('מיקום')}
          placeholder={t('האולם / כתובת משחק חוץ')}
          error={formState.errors.location?.message}
          {...register('location')}
        />
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('שמירה')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
