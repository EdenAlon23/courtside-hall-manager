import { zodResolver } from '@hookform/resolvers/zod'
import { useForm, useWatch } from 'react-hook-form'
import type { CoachOption, TeamDetails, UpsertTeamRequest } from '../models/team'
import { teamSchema, type TeamForm, type TeamFormInput } from '../schemas/teamSchemas'
import { TEAM_COLORS } from '../utils/teamLabels'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { TeamImagePicker } from './TeamImagePicker'
import { t } from '../i18n'

interface TeamFormDialogProps {
  team: TeamDetails | null
  /** Admins pick the coach; for a coach the server makes them the team's coach. */
  coaches: CoachOption[] | null
  isSaving: boolean
  error: unknown
  onSave: (request: UpsertTeamRequest) => void
  onClose: () => void
}

export function TeamFormDialog({ team, coaches, isSaving, error, onSave, onClose }: TeamFormDialogProps) {
  const { register, handleSubmit, setValue, control, formState } = useForm<TeamFormInput, unknown, TeamForm>({
    resolver: zodResolver(teamSchema),
    defaultValues: {
      name: team?.name ?? '',
      ageGroup: team?.ageGroup ?? '',
      color: team?.color ?? TEAM_COLORS[0],
      isActive: team?.isActive ?? true,
      coachUserId: team?.coachUserId ?? coaches?.[0]?.id ?? '',
    },
  })
  const color = useWatch({ control, name: 'color' })

  const submit = (values: TeamForm) =>
    onSave({
      name: values.name,
      ageGroup: values.ageGroup || null,
      color: values.color.toUpperCase(),
      isActive: values.isActive,
      coachUserId: coaches && values.coachUserId ? values.coachUserId : null,
    })

  return (
    <Modal title={team ? t('עריכת {name}', { name: team.name }) : t('קבוצה חדשה')} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <FormAlert error={error} />
        <FormField label={t('שם הקבוצה')} error={formState.errors.name?.message} {...register('name')} />
        <FormField label={t('שכבת גיל')} placeholder={t('למשל U16, בוגרים')} error={formState.errors.ageGroup?.message} {...register('ageGroup')} />
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">{t('צבע ביומן')}</legend>
          <div className="flex flex-wrap gap-2">
            {TEAM_COLORS.map((option) => (
              <button
                key={option}
                type="button"
                aria-label={t('צבע {color}', { color: option })}
                aria-pressed={color.toUpperCase() === option}
                onClick={() => setValue('color', option, { shouldValidate: true })}
                className="size-9 rounded-full ring-offset-2 aria-pressed:ring-2 aria-pressed:ring-ink"
                style={{ backgroundColor: option }}
              />
            ))}
          </div>
          {formState.errors.color ? <p className="text-sm text-red-700">{formState.errors.color.message}</p> : null}
        </fieldset>
        {team?.canManage ? <TeamImagePicker team={team} /> : <p className="text-xs text-slate-500">{t('אפשר להוסיף תמונת קבוצה אחרי השמירה.')}</p>}
        {coaches ? (
          <SelectField
            label={t('מאמן/ת')}
            options={coaches.map((c) => ({ value: c.id, label: c.fullName }))}
            error={formState.errors.coachUserId?.message}
            {...register('coachUserId')}
          />
        ) : null}
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" className="size-5 accent-brand-600" {...register('isActive')} />
          {t('קבוצה פעילה')}
        </label>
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
