import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import type { AddPlayerRequest, RosterEntry, UpdateMembershipRequest, UpdatePlayerRequest } from '../models/team'
import { playerSchema, type PlayerForm, type PlayerFormInput } from '../schemas/teamSchemas'
import { formatPhone } from '../utils/phone'
import { MEMBER_ROLE_LABELS } from '../utils/teamLabels'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface PlayerFormDialogProps {
  player: RosterEntry | null
  isSaving: boolean
  error: unknown
  onAdd: (request: AddPlayerRequest) => void
  onUpdate: (details: UpdatePlayerRequest, membership: UpdateMembershipRequest) => void
  onClose: () => void
}

const JERSEY_TAKEN_HINT = t('מספר החולצה או הטלפון כבר בשימוש בקבוצה.')

/** Add a new player to a team, or edit an existing one. Phones are normalized to E.164 by the server. */
export function PlayerFormDialog({ player, isSaving, error, onAdd, onUpdate, onClose }: PlayerFormDialogProps) {
  const { register, handleSubmit, control, formState } = useForm<PlayerFormInput, unknown, PlayerForm>({
    resolver: zodResolver(playerSchema),
    defaultValues: {
      fullName: player?.fullName ?? '',
      phone: player ? formatPhone(player.phoneE164) : '',
      email: player?.email ?? '',
      birthDate: player?.birthDate ?? '',
      guardianName: player?.guardianName ?? '',
      guardianPhone: player?.guardianPhoneE164 ? formatPhone(player.guardianPhoneE164) : '',
      consentMessaging: player?.consentMessaging ?? false,
      jerseyNumber: player?.jerseyNumber ?? '',
      role: player?.role ?? 'Player',
    },
  })
  const consent = useWatch({ control, name: 'consentMessaging' })

  const submit = (values: PlayerForm) => {
    const details: UpdatePlayerRequest = {
      fullName: values.fullName,
      phone: values.phone,
      email: values.email || null,
      birthDate: values.birthDate || null,
      guardianName: values.guardianName || null,
      guardianPhone: values.guardianPhone || null,
      consentMessaging: values.consentMessaging,
    }
    const membership: UpdateMembershipRequest = { jerseyNumber: values.jerseyNumber === '' ? null : values.jerseyNumber, role: values.role }
    if (player) onUpdate(details, membership)
    else onAdd({ ...details, ...membership })
  }

  return (
    <Modal title={player ? t('עריכת {name}', { name: player.fullName }) : t('שחקן חדש')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        {error ? (
          <div className="space-y-1">
            <FormAlert error={error} />
            {error instanceof Error && 'status' in error && error.status === 409 ? (
              <p className="text-xs text-slate-600">{JERSEY_TAKEN_HINT}</p>
            ) : null}
          </div>
        ) : null}
        <FormField label={t('שם מלא')} autoComplete="off" error={formState.errors.fullName?.message} {...register('fullName')} />
        <FormField
          label={t('טלפון נייד')}
          type="tel"
          inputMode="tel"
          dir="ltr"
          placeholder="050-000-0000"
          error={formState.errors.phone?.message}
          {...register('phone')}
        />
        <div className="grid grid-cols-2 gap-3">
          <FormField
            label={t('מספר חולצה')}
            type="number"
            inputMode="numeric"
            min={0}
            max={99}
            error={formState.errors.jerseyNumber?.message}
            {...register('jerseyNumber')}
          />
          <SelectField
            label={t('תפקיד')}
            options={Object.entries(MEMBER_ROLE_LABELS).map(([value, label]) => ({ value, label }))}
            {...register('role')}
          />
        </div>
        <details className="rounded-xl bg-slate-50 p-3 text-sm" open={Boolean(player?.guardianName || player?.email)}>
          <summary className="cursor-pointer font-medium">{t('פרטים נוספים (אימייל, תאריך לידה, הורה)')}</summary>
          <div className="mt-3 space-y-3">
            <FormField label={t('אימייל')} type="email" dir="ltr" error={formState.errors.email?.message} {...register('email')} />
            <FormField label={t('תאריך לידה')} type="date" error={formState.errors.birthDate?.message} {...register('birthDate')} />
            <FormField label={t('שם הורה/אפוטרופוס')} error={formState.errors.guardianName?.message} {...register('guardianName')} />
            <FormField
              label={t('טלפון הורה')}
              type="tel"
              inputMode="tel"
              dir="ltr"
              error={formState.errors.guardianPhone?.message}
              {...register('guardianPhone')}
            />
          </div>
        </details>
        <label className="flex items-start gap-2 text-sm">
          <input type="checkbox" className="mt-0.5 size-5 accent-brand-600" {...register('consentMessaging')} />
          <span>
            {t('השחקן (או ההורה) הסכים לקבל הודעות SMS/WhatsApp')}
            {!consent ? (
              <span className="block text-xs text-slate-500">{t('בלי הסכמה הודעות SMS/WhatsApp לא יישלחו אליו (רק באפליקציה).')}</span>
            ) : null}
          </span>
        </label>
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {player ? t('שמירה') : t('הוספה לקבוצה')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
