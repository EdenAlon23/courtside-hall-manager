import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Button } from '../components/Button'
import { FormAlert } from '../components/FormAlert'
import { FormField } from '../components/FormField'
import { SuccessNotice } from '../components/SuccessNotice'
import { useAuth } from '../hooks/useAuth'
import { isSharedDemoAccount, type User } from '../models/auth'
import { changePasswordSchema, profileSchema, type ChangePasswordForm, type ProfileForm } from '../schemas/authSchemas'
import { ApiError } from '../services/apiClient'
import { formatPhone } from '../utils/phone'
import { ROLE_LABELS } from '../utils/roles'
import { t } from '../i18n'

/**
 * The signed-in user's own page: name and phone, and a password change.
 * E-mail and role are shown but not editable here (role changes are an admin action).
 */
export function ProfilePage() {
  const { user } = useAuth()
  if (!user) return null // RequireAuth renders the page only with a user
  const isDemo = isSharedDemoAccount(user)

  return (
    <div className="mx-auto max-w-lg space-y-6">
      <header className="space-y-1">
        <h1 className="text-2xl font-black sm:text-3xl">{t('הפרופיל שלי')}</h1>
        <p className="text-sm text-slate-600">
          <span dir="ltr">{user.email}</span> · {ROLE_LABELS[user.role]}
        </p>
      </header>

      {isDemo ? (
        <p role="note" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {t('זה חשבון דמו משותף, ולכן אי אפשר לשנות אותו. כדי לערוך פרופיל, הירשמו עם המייל שלכם.')}
        </p>
      ) : null}

      <ProfileDetails key={user.id} user={user} disabled={isDemo} />
      <PasswordChange disabled={isDemo} />
    </div>
  )
}

function ProfileDetails({ user, disabled }: { user: User; disabled: boolean }) {
  const { updateProfile } = useAuth()
  const [error, setError] = useState<unknown>(null)
  const [saved, setSaved] = useState(false)
  const { register, handleSubmit, formState, reset } = useForm<ProfileForm>({
    resolver: zodResolver(profileSchema),
    defaultValues: { fullName: user.fullName, phone: user.phone ? formatPhone(user.phone) : '' },
  })

  const save = async (values: ProfileForm) => {
    setError(null)
    setSaved(false)
    try {
      const updated = await updateProfile({ fullName: values.fullName, phone: values.phone || null })
      reset({ fullName: updated.fullName, phone: updated.phone ? formatPhone(updated.phone) : '' })
      setSaved(true)
    } catch (e) {
      setError(e)
    }
  }

  return (
    <section aria-labelledby="details-heading" className="card space-y-4 rounded-2xl p-5 ring-1 ring-slate-200">
      <h2 id="details-heading" className="text-lg font-bold">
        {t('פרטים אישיים')}
      </h2>
      {saved ? <SuccessNotice message={t('הפרטים נשמרו.')} onClose={() => setSaved(false)} /> : null}
      <form noValidate onSubmit={(e) => void handleSubmit(save)(e)} className="space-y-4">
        <FormAlert error={error} />
        <fieldset disabled={disabled} className="space-y-4">
          <FormField label={t('שם מלא')} autoComplete="name" error={formState.errors.fullName?.message} {...register('fullName')} />
          <FormField
            label={t('טלפון')}
            type="tel"
            autoComplete="tel"
            dir="ltr"
            hint={t('לא חובה. משמש לתזכורות ולהודעות מהמאמן.')}
            error={formState.errors.phone?.message}
            {...register('phone')}
          />
          <Button type="submit" isLoading={formState.isSubmitting} disabled={!formState.isDirty}>
            {t('שמירה')}
          </Button>
        </fieldset>
      </form>
    </section>
  )
}

function PasswordChange({ disabled }: { disabled: boolean }) {
  const { changePassword } = useAuth()
  const [error, setError] = useState<unknown>(null)
  const [saved, setSaved] = useState(false)
  const {
    register,
    handleSubmit,
    formState,
    reset,
    setError: setFieldError,
  } = useForm<ChangePasswordForm>({
    resolver: zodResolver(changePasswordSchema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  })

  const save = async (values: ChangePasswordForm) => {
    setError(null)
    setSaved(false)
    try {
      await changePassword({ currentPassword: values.currentPassword, newPassword: values.newPassword })
      reset()
      setSaved(true)
    } catch (e) {
      // The server answers a wrong current password with a field error; show it next to that field.
      if (e instanceof ApiError && e.status === 400 && e.fieldErrors.currentPassword) {
        setFieldError('currentPassword', { message: t('הסיסמה הנוכחית שגויה') })
      } else if (e instanceof ApiError && e.status === 400 && e.fieldErrors.newPassword) {
        setFieldError('newPassword', { message: t('הסיסמה החדשה נפוצה מדי או לא עומדת בדרישות') })
      } else {
        setError(e)
      }
    }
  }

  return (
    <section aria-labelledby="password-heading" className="card space-y-4 rounded-2xl p-5 ring-1 ring-slate-200">
      <div>
        <h2 id="password-heading" className="text-lg font-bold">
          {t('שינוי סיסמה')}
        </h2>
        <p className="text-xs text-slate-500">{t('אחרי השינוי, כל מכשיר אחר שמחובר לחשבון ינותק.')}</p>
      </div>
      {saved ? <SuccessNotice message={t('הסיסמה עודכנה, ומכשירים אחרים נותקו.')} onClose={() => setSaved(false)} /> : null}
      <form noValidate onSubmit={(e) => void handleSubmit(save)(e)} className="space-y-4">
        <FormAlert error={error} />
        <fieldset disabled={disabled} className="space-y-4">
          <FormField
            label={t('סיסמה נוכחית')}
            type="password"
            autoComplete="current-password"
            dir="ltr"
            error={formState.errors.currentPassword?.message}
            {...register('currentPassword')}
          />
          <FormField
            label={t('סיסמה חדשה')}
            type="password"
            autoComplete="new-password"
            dir="ltr"
            hint={t('לפחות 10 תווים.')}
            error={formState.errors.newPassword?.message}
            {...register('newPassword')}
          />
          <FormField
            label={t('אימות סיסמה חדשה')}
            type="password"
            autoComplete="new-password"
            dir="ltr"
            error={formState.errors.confirmPassword?.message}
            {...register('confirmPassword')}
          />
          <Button type="submit" isLoading={formState.isSubmitting}>
            {t('עדכון סיסמה')}
          </Button>
        </fieldset>
      </form>
    </section>
  )
}
