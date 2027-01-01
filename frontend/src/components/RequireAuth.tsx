import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import type { UserRole } from '../models/auth'
import { BallLoader } from './BallLoader'
import { t } from '../i18n'

interface RequireAuthProps {
  children: ReactNode
  roles?: UserRole[]
}

/** Route guard. UX only: every endpoint enforces the same rules on the server. */
export function RequireAuth({ children, roles }: RequireAuthProps) {
  const { user, status } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <BallLoader label={t('טוען…')} />
  }
  if (!user) {
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  }
  if (roles && !roles.includes(user.role)) {
    return (
      <p role="alert" className="text-red-700">
        {t('אין לך הרשאה לדף הזה.')}
      </p>
    )
  }
  return <>{children}</>
}
