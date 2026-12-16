import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useRef } from 'react'
import { useForm } from 'react-hook-form'
import type { Court, UpsertCourtRequest } from '../models/court'
import { courtSchema, type CourtForm, type CourtFormInput } from '../schemas/courtSchemas'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { t } from '../i18n'

interface CourtFormDialogProps {
  court: Court | null
  isSaving: boolean
  error: unknown
  onSave: (request: UpsertCourtRequest) => void
  onClose: () => void
}

/** Native <dialog>: focus trapping, Esc-to-close and the backdrop come from the browser for free. */
export function CourtFormDialog({ court, isSaving, error, onSave, onClose }: CourtFormDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const { register, handleSubmit, formState } = useForm<CourtFormInput, unknown, CourtForm>({
    resolver: zodResolver(courtSchema),
    defaultValues: {
      name: court?.name ?? '',
      description: court?.description ?? '',
      hourlyRate: court?.hourlyRate ?? 150,
      peakHourlyRate: court?.peakHourlyRate ?? '',
      isActive: court?.isActive ?? true,
      allowsHalfBooking: court?.allowsHalfBooking ?? true,
      sortOrder: court?.sortOrder ?? 0,
    },
  })

  useEffect(() => {
    dialogRef.current?.showModal()
  }, [])

  const submit = (values: CourtForm) =>
    onSave({
      name: values.name,
      description: values.description || null,
      hourlyRate: values.hourlyRate,
      peakHourlyRate: values.peakHourlyRate === '' || values.peakHourlyRate === undefined ? null : values.peakHourlyRate,
      isActive: values.isActive,
      allowsHalfBooking: values.allowsHalfBooking,
      sortOrder: values.sortOrder,
    })

  return (
    <dialog
      ref={dialogRef}
      onClose={onClose}
      aria-labelledby="court-dialog-title"
      className="m-auto w-[min(32rem,calc(100%-2rem))] rounded-2xl bg-white p-0 text-ink shadow-xl ring-1 ring-slate-200 backdrop:bg-night/70 backdrop:backdrop-blur-sm animate-pop"
    >
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4 p-5">
        <h2 id="court-dialog-title" className="text-lg font-bold">
          {court ? t('עריכת {name}', { name: court.name }) : t('מגרש חדש')}
        </h2>
        <FormAlert error={error} />
        <FormField label={t('שם')} error={formState.errors.name?.message} {...register('name')} />
        <FormField label={t('תיאור')} error={formState.errors.description?.message} {...register('description')} />
        <div className="grid grid-cols-2 gap-3">
          <FormField
            label={t('תעריף לשעה (₪)')}
            type="number"
            inputMode="decimal"
            min={1}
            error={formState.errors.hourlyRate?.message}
            {...register('hourlyRate')}
          />
          <FormField
            label={t('תעריף שיא (₪)')}
            type="number"
            inputMode="decimal"
            error={formState.errors.peakHourlyRate?.message}
            {...register('peakHourlyRate')}
          />
        </div>
        <FormField
          label={t('סדר תצוגה')}
          type="number"
          inputMode="numeric"
          min={0}
          error={formState.errors.sortOrder?.message}
          {...register('sortOrder')}
        />
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" className="size-5 accent-brand-600" {...register('isActive')} />
          {t('מגרש פעיל')}
        </label>
        <label className="flex items-start gap-2 text-sm">
          <input type="checkbox" className="mt-0.5 size-5 accent-brand-600" {...register('allowsHalfBooking')} />
          <span>
            {t('אפשר להזמין חצי מגרש')}
            <span className="block text-xs text-slate-500">{t('שתי קבוצות יכולות להתאמן במקביל, כל אחת בחצי ובחצי מחיר.')}</span>
          </span>
        </label>
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={() => dialogRef.current?.close()}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('שמירה')}
          </Button>
        </div>
      </form>
    </dialog>
  )
}
