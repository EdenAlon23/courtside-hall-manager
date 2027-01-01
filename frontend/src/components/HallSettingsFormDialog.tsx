import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useRef } from 'react'
import { useForm } from 'react-hook-form'
import type { HallSettings, UpdateHallSettingsRequest } from '../models/court'
import { hallSettingsSchema, type HallSettingsForm, type HallSettingsFormInput } from '../schemas/hallSettingsSchema'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface HallSettingsFormDialogProps {
  settings: HallSettings
  isSaving: boolean
  error: unknown
  onSave: (request: UpdateHallSettingsRequest) => void
  onClose: () => void
}

const hhmm = (time: string | null) => time?.slice(0, 5) ?? ''
/** The API's TimeOnly expects "HH:mm:ss". */
const withSeconds = (time: string) => `${time}:00`

export function HallSettingsFormDialog({ settings, isSaving, error, onSave, onClose }: HallSettingsFormDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const { register, handleSubmit, formState } = useForm<HallSettingsFormInput, unknown, HallSettingsForm>({
    resolver: zodResolver(hallSettingsSchema),
    defaultValues: {
      name: settings.name,
      address: settings.address ?? '',
      openTime: hhmm(settings.openTime),
      closeTime: hhmm(settings.closeTime),
      slotMinutes: String(settings.slotMinutes),
      minBookingMinutes: settings.minBookingMinutes,
      cancellationHours: settings.cancellationHours,
      requiresApproval: settings.requiresApproval,
      peakStart: hhmm(settings.peakStart),
      peakEnd: hhmm(settings.peakEnd),
    },
  })
  const errors = formState.errors

  useEffect(() => {
    dialogRef.current?.showModal()
  }, [])

  const submit = (v: HallSettingsForm) =>
    onSave({
      name: v.name,
      address: v.address || null,
      openTime: withSeconds(v.openTime),
      closeTime: withSeconds(v.closeTime),
      slotMinutes: v.slotMinutes,
      minBookingMinutes: v.minBookingMinutes,
      cancellationHours: v.cancellationHours,
      requiresApproval: v.requiresApproval,
      peakStart: v.peakStart ? withSeconds(v.peakStart) : null,
      peakEnd: v.peakStart && v.peakEnd ? withSeconds(v.peakEnd) : null,
    })

  return (
    <dialog
      ref={dialogRef}
      onClose={onClose}
      aria-labelledby="hall-settings-title"
      className="m-auto w-[min(34rem,calc(100%-2rem))] rounded-2xl bg-white p-0 text-ink shadow-xl ring-1 ring-slate-200 backdrop:bg-night/70 backdrop:backdrop-blur-sm animate-pop"
    >
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4 p-5">
        <h2 id="hall-settings-title" className="text-lg font-bold">
          {t('עריכת הגדרות האולם')}
        </h2>
        <FormAlert error={error} />
        <FormField label={t('שם האולם')} error={errors.name?.message} {...register('name')} />
        <FormField
          label={t('כתובת')}
          hint={t('מופיעה לשחקנים עם כפתורי ניווט ל-Google Maps ול-Waze.')}
          autoComplete="street-address"
          error={errors.address?.message}
          {...register('address')}
        />
        <div className="grid grid-cols-2 gap-3">
          <FormField label={t('פתיחה')} type="time" error={errors.openTime?.message} {...register('openTime')} />
          <FormField label={t('סגירה')} type="time" error={errors.closeTime?.message} {...register('closeTime')} />
          <FormField label={t('תחילת שעות שיא')} type="time" error={errors.peakStart?.message} {...register('peakStart')} />
          <FormField label={t('סוף שעות שיא')} type="time" error={errors.peakEnd?.message} {...register('peakEnd')} />
          <SelectField
            label={t('יחידת זמן')}
            options={[15, 30, 60].map((m) => ({ value: String(m), label: t('{count} דקות', { count: m }) }))}
            error={errors.slotMinutes?.message}
            {...register('slotMinutes')}
          />
          <FormField
            label={t('הזמנה מינימלית (דקות)')}
            type="number"
            inputMode="numeric"
            error={errors.minBookingMinutes?.message}
            {...register('minBookingMinutes')}
          />
        </div>
        <FormField
          label={t('ביטול ללא חיוב עד (שעות לפני)')}
          type="number"
          inputMode="numeric"
          error={errors.cancellationHours?.message}
          {...register('cancellationHours')}
        />
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" className="size-5 accent-brand-600" {...register('requiresApproval')} />
          {t('הזמנות של מאמנים ושחקנים דורשות אישור מנהל')}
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
