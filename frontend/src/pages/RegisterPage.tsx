import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate } from 'react-router'
import { Button } from '../components/Button'
import { FormAlert } from '../components/FormAlert'
import { FormField } from '../components/FormField'
import { useAuth } from '../hooks/useAuth'
import { registerSchema, type RegisterForm } from '../schemas/authSchemas'
import { ApiError } from '../services/apiClient'
import { returnPath } from '../utils/returnPath'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

export function RegisterPage() {
  const { register: registerUser } = useAuth()
  const navigate = useNavigate()
  const from = returnPath(useLocation().state)
  const [error, setError] = useState<unknown>(null)
  const { register, handleSubmit, formState, setError: setFieldError } = useForm<RegisterForm>({
    resolver: zodResolver(registerSchema),
    defaultValues: { acceptedPrivacyPolicy: false },
  })

  const onSubmit = async (values: RegisterForm) => {
    setError(null)
    try {
      await registerUser({ ...values, phone: values.phone || undefined })
      await navigate(from, { replace: true })
    } catch (e) {
      // Surface server-side field errors next to the matching inputs.
      if (e instanceof ApiError && Object.keys(e.fieldErrors).length > 0) {
        for (const [field, messages] of Object.entries(e.fieldErrors)) {
          if (field in values) setFieldError(field as keyof RegisterForm, { message: messages[0] ?? t('ערך לא תקין') })
        }
      } else {
        setError(e)
      }
    }
  }

  return (
    <div className="mx-auto max-w-sm space-y-6">
      <PageHeader title={t('הרשמה')} />
      <form noValidate onSubmit={(e) => void handleSubmit(onSubmit)(e)} className="space-y-4">
        <FormAlert error={error} />
        <FormField label={t('שם מלא')} autoComplete="name" error={formState.errors.fullName?.message} {...register('fullName')} />
        <FormField label={t('מייל')} type="email" autoComplete="email" dir="ltr" error={formState.errors.email?.message} {...register('email')} />
        <FormField
          label={t('טלפון (לא חובה)')}
          type="tel"
          autoComplete="tel"
          dir="ltr"
          placeholder="050-1234567"
          error={formState.errors.phone?.message}
          {...register('phone')}
        />
        <FormField
          label={t('סיסמה')}
          type="password"
          autoComplete="new-password"
          dir="ltr"
          hint={t('לפחות 10 תווים')}
          error={formState.errors.password?.message}
          {...register('password')}
        />
        <div>
          <label className="flex items-start gap-2 text-sm">
            <input type="checkbox" className="mt-0.5 size-5 accent-brand-600" {...register('acceptedPrivacyPolicy')} />
            <span>
              {t('קראתי את')}{' '}
              <Link to="/privacy" target="_blank" className="font-semibold text-brand-700 underline">
                {t('מדיניות הפרטיות')}
              </Link>{' '}
              {t('ואני מבין/ה אילו פרטים נשמרים ולמה.')}
            </span>
          </label>
          {formState.errors.acceptedPrivacyPolicy?.message ? (
            <p role="alert" className="mt-1 text-xs text-red-700">
              {formState.errors.acceptedPrivacyPolicy.message}
            </p>
          ) : null}
        </div>
        <Button type="submit" className="w-full" isLoading={formState.isSubmitting}>
          {t('יצירת חשבון')}
        </Button>
        <p className="text-xs text-slate-500">{t('חשבון חדש נפתח כשחקן, ואפשר להזמין איתו מגרש מיד. מנהל האולם יכול לשדרג למאמן.')}</p>
      </form>
      <p className="text-center text-sm">
        {t('כבר רשום?')}{' '}
        <Link to="/login" state={{ from }} className="font-semibold text-brand-700 underline">
          {t('כניסה')}
        </Link>
      </p>
    </div>
  )
}
