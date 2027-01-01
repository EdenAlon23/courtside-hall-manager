import { Link } from 'react-router'
import { useAuth } from '../../hooks/useAuth'
import { NEW_BOOKING_PATH } from '../../utils/bookingDraft'
import { Icon } from '../Icon'
import { t } from '../../i18n'

/** "Book a court": opens the form on the first free time. A visitor signs in first and comes back to the open form. */
export function BookCourtLink({ to = NEW_BOOKING_PATH, className = '' }: { to?: string; className?: string }) {
  const { user, status } = useAuth()
  const isVisitor = !user && status !== 'loading'
  return (
    <Link
      to={isVisitor ? '/login' : to}
      state={isVisitor ? { from: to } : undefined}
      className={`inline-flex min-h-11 items-center justify-center gap-2 rounded-xl bg-brand-600 bg-[linear-gradient(180deg,rgb(255_255_255/0.14),transparent)] px-4 font-semibold whitespace-nowrap text-snow shadow-glow transition hover:bg-brand-800 ${className}`}
    >
      <Icon name="plus" />
      {t('הזמנת מגרש')}
    </Link>
  )
}
