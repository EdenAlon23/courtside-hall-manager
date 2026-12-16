import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useLocation, useNavigate } from 'react-router'
import { Button } from '../components/Button'
import { FormAlert } from '../components/FormAlert'
import { FormField } from '../components/FormField'
import { useAuth } from '../hooks/useAuth'
import { loginSchema, type LoginForm } from '../schemas/authSchemas'

/** Public demo accounts (also listed in the README). They hold fictional seed data only. */
const DEMO_ACCOUNTS = [
  { label: 'מנהל אולם', email: 'admin@courtside.demo', password: 'Demo!Admin2026' },
  { label: 'מאמן', email: 'coach@courtside.demo', password: 'Demo!Coach2026' },
  { label: 'שחקן', email: 'player@courtside.demo', password: 'Demo!Player2026' },
] as const

export function LoginPage() {
  const { login, logout, user } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [error, setError] = useState<unknown>(null)
  const from = (location.state as { from?: string } | null)?.from ?? '/'

  const { register, handleSubmit, formState } = useForm<LoginForm>({ resolver: zodResolver(loginSchema) })

  const signIn = async (values: LoginForm) => {
    setError(null)
    try {
      // Switching accounts: end the old session first so its refresh token is revoked, not just overwritten.
      if (user) await logout()
      await login(values)
      await navigate(from, { replace: true })
    } catch (e) {
      setError(e)
    }
  }

  return (
    <div className="mx-auto max-w-sm space-y-6">
      <h1 className="text-2xl font-extrabold">כניסה</h1>

      {user ? (
        <section aria-label="החשבון המחובר" className="space-y-3 rounded-2xl bg-slate-50 p-4 ring-1 ring-slate-200">
          <p className="text-sm">
            מחובר/ת כ-<strong>{user.fullName}</strong>{' '}
            <span dir="ltr" className="text-slate-500">
              ({user.email})
            </span>
          </p>
          <div className="flex flex-wrap gap-2">
            <Button onClick={() => void navigate(from, { replace: true })}>המשך</Button>
            <Button variant="secondary" onClick={() => void logout()}>
              החלפת חשבון
            </Button>
          </div>
        </section>
      ) : null}

      <section aria-labelledby="demo-heading" className="space-y-2 rounded-2xl bg-brand-50 p-4 ring-1 ring-brand-100">
        <h2 id="demo-heading" className="text-sm font-bold">
          כניסה מהירה לדמו
        </h2>
        <div className="grid grid-cols-3 gap-2">
          {DEMO_ACCOUNTS.map((account) => (
            <Button
              key={account.email}
              variant="secondary"
              className="text-sm"
              disabled={formState.isSubmitting}
              onClick={() => void signIn({ email: account.email, password: account.password })}
            >
              {account.label}
            </Button>
          ))}
        </div>
        <p className="text-xs text-slate-600">בפעם הראשונה השרת עשוי להתעורר עד דקה.</p>
      </section>

      <form noValidate onSubmit={(e) => void handleSubmit(signIn)(e)} className="space-y-4">
        <FormAlert error={error} />
        <FormField
          label="מייל"
          type="email"
          autoComplete="email"
          dir="ltr"
          error={formState.errors.email?.message}
          {...register('email')}
        />
        <FormField
          label="סיסמה"
          type="password"
          autoComplete="current-password"
          dir="ltr"
          error={formState.errors.password?.message}
          {...register('password')}
        />
        <Button type="submit" className="w-full" isLoading={formState.isSubmitting}>
          כניסה
        </Button>
      </form>

      <p className="text-center text-sm">
        אין לך חשבון?{' '}
        <Link to="/register" className="font-semibold text-brand-700 underline">
          הרשמה
        </Link>
      </p>
    </div>
  )
}
