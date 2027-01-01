import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import type { Court } from '../models/court'
import type { CreateSeriesRequest, IsoDate, SeriesResult, TeamSummary } from '../models/booking'
import { seriesSchema, type SeriesForm, type SeriesFormInput } from '../schemas/bookingSchemas'
import { OCCURRENCE_LABELS } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { addDays, DAY_LABELS, dayOfWeek, formatDayHeading, formatDuration } from '../utils/hallTime'
import { refusalMessage } from '../utils/apiErrors'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { CourtAreaPicker } from './CourtAreaPicker'
import { t } from '../i18n'

interface SeriesDialogProps {
  courts: Court[]
  teams: TeamSummary[]
  defaultDate: IsoDate
  startTimes: string[]
  durations: number[]
  preview: SeriesResult | null
  isSaving: boolean
  error: unknown
  onPreview: (request: CreateSeriesRequest) => void
  onConfirm: (request: CreateSeriesRequest) => void
  onClose: () => void
}

const STATE_STYLES = { Available: 'text-emerald-700', Conflict: 'text-red-700 font-semibold', Past: 'text-slate-400' } as const

/** Weekly fixed slot in two steps: a dry run that lists every date (free / taken / past), then an explicit confirm. */
export function SeriesDialog(props: SeriesDialogProps) {
  const { courts, teams, defaultDate, startTimes, durations, preview, isSaving, error, onPreview, onConfirm, onClose } = props
  const [request, setRequest] = useState<CreateSeriesRequest | null>(null)
  const { register, handleSubmit, formState, control, setValue } = useForm<SeriesFormInput, unknown, SeriesForm>({
    resolver: zodResolver(seriesSchema),
    defaultValues: {
      courtId: courts[0]?.id ?? '',
      teamId: teams[0]?.id ?? '',
      startTime: startTimes.includes('19:00') ? '19:00' : (startTimes[0] ?? ''),
      durationMinutes: durations.includes(120) ? 120 : (durations[0] ?? 60),
      fromDate: defaultDate,
      toDate: addDays(defaultDate, 8 * 7 - 1),
      notes: '',
      area: 'Full',
    },
  })

  const [fromDate, courtId, area] = useWatch({ control, name: ['fromDate', 'courtId', 'area'] })
  const allowsHalf = courts.find((c) => c.id === courtId)?.allowsHalfBooking ?? false

  const check = (values: SeriesForm) => {
    const built: CreateSeriesRequest = {
      courtId: values.courtId,
      teamId: values.teamId || null,
      dayOfWeek: dayOfWeek(values.fromDate),
      startTime: values.startTime,
      durationMinutes: values.durationMinutes,
      fromDate: values.fromDate,
      toDate: values.toDate,
      notes: values.notes.trim() || null,
      area: allowsHalf ? values.area : 'Full',
    }
    setRequest(built)
    onPreview(built)
  }

  const available = preview?.occurrences.filter((o) => o.state === 'Available').length ?? 0

  return (
    <Modal title={t('הזמנה קבועה (סדרה שבועית)')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(check)(e)} className="space-y-4">
        <FormAlert error={error} message={refusalMessage(error)} />
        <SelectField label={t('מגרש')} options={courts.map((c) => ({ value: c.id, label: c.name }))} {...register('courtId')} />
        <SelectField
          label={t('קבוצה')}
          options={[...teams.map((t) => ({ value: t.id, label: t.name })), { value: '', label: t('בלי קבוצה') }]}
          {...register('teamId')}
        />
        <div className="grid grid-cols-2 gap-3">
          <FormField
            label={t('מתאריך')}
            type="date"
            hint={fromDate ? t('כל יום {day}', { day: DAY_LABELS[dayOfWeek(fromDate)] }) : undefined}
            error={formState.errors.fromDate?.message}
            {...register('fromDate')}
          />
          <FormField label={t('עד תאריך')} type="date" error={formState.errors.toDate?.message} {...register('toDate')} />
        </div>
        <div className="grid grid-cols-2 gap-3">
          <SelectField label={t('שעה')} options={startTimes.map((t) => ({ value: t, label: t }))} {...register('startTime')} />
          <SelectField
            label={t('משך')}
            options={durations.map((d) => ({ value: String(d), label: formatDuration(d) }))}
            {...register('durationMinutes')}
          />
        </div>
        <CourtAreaPicker value={allowsHalf ? area : 'Full'} onChange={(next) => setValue('area', next)} allowsHalf={allowsHalf} />

        {/* Always mounted: screen readers announce a change inside a live region, not a region that appears with its text. */}
        <p role="status" className={preview ? 'text-sm' : 'sr-only'}>
          {preview
            ? t('{available} מתוך {total} תאריכים פנויים · {price} למפגש', { available, total: preview.occurrences.length, price: formatShekels(preview.pricePerOccurrence) })
            : ''}
        </p>
        {preview ? (
          <section aria-label={t('תצוגה מקדימה')} className="space-y-2 rounded-xl bg-slate-50 p-3 ring-1 ring-slate-200">
            <ul className="max-h-48 space-y-1 overflow-y-auto text-sm">
              {preview.occurrences.map((o) => (
                <li key={o.date} className="flex justify-between">
                  <span>{formatDayHeading(o.date)}</span>
                  <span className={STATE_STYLES[o.state]}>{OCCURRENCE_LABELS[o.state]}</span>
                </li>
              ))}
            </ul>
            <p className="text-xs text-slate-500">{t('תאריכים תפוסים לא ייווצרו. שאר התאריכים יוזמנו בפעולה אחת.')}</p>
          </section>
        ) : null}

        <div className="flex flex-wrap justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" variant={preview ? 'secondary' : 'primary'} isLoading={isSaving && !preview}>
            {t('בדיקת זמינות')}
          </Button>
          {preview && request ? (
            <Button isLoading={isSaving} disabled={available === 0} onClick={() => onConfirm(request)}>
              {t('יצירת {count} הזמנות', { count: available })}
            </Button>
          ) : null}
        </div>
      </form>
    </Modal>
  )
}
