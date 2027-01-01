import { Link } from 'react-router'
import type { UserRole } from '../../models/auth'
import { NEW_BOOKING_PATH } from '../../utils/bookingDraft'
import { Icon, type IconName } from '../Icon'
import { t } from '../../i18n'

interface Shortcut {
  to: string
  label: string
  icon: IconName
}

function shortcutsFor(role: UserRole): Shortcut[] {
  const book: Shortcut = { to: NEW_BOOKING_PATH, label: t('הזמנת מגרש'), icon: 'plus' }
  switch (role) {
    case 'Player':
      return [
        book,
        { to: '/bookings', label: t('ההזמנות שלי'), icon: 'bookings' },
        { to: '/schedule', label: t('הלו״ז שלי'), icon: 'schedule' },
        { to: '/inbox', label: t('הודעות'), icon: 'mail' },
        { to: '/calendar', label: t('יומן האולם'), icon: 'calendar' },
        { to: '/stats', label: t('סטטיסטיקה'), icon: 'stats' },
      ]
    case 'Coach':
      return [
        book,
        { to: '/bookings', label: t('ההזמנות שלי'), icon: 'bookings' },
        { to: '/teams', label: t('הקבוצות שלי'), icon: 'teams' },
        { to: '/stats', label: t('סטטיסטיקה'), icon: 'stats' },
      ]
    case 'Admin':
      return [
        book,
        { to: '/admin/users', label: t('ניהול משתמשים'), icon: 'users' },
        { to: '/admin/settings', label: t('הגדרות אולם'), icon: 'settings' },
        { to: '/admin/audit', label: t('יומן ביקורת'), icon: 'audit' },
      ]
  }
}

/** Always on the page, also when the numbers could not be loaded. */
export function HomeShortcuts({ role }: { role: UserRole }) {
  return (
    <nav aria-label={t('קיצורי דרך')}>
      <ul className="grid grid-cols-2 gap-2 lg:grid-cols-4">
        {shortcutsFor(role).map((shortcut) => (
          <li key={shortcut.to}>
            <Link
              to={shortcut.to}
              className="flex min-h-12 items-center gap-2.5 rounded-xl px-3 py-2 text-sm font-semibold text-slate-700 ring-1 ring-slate-200 transition hover:bg-slate-50 hover:ring-brand-500/60"
            >
              <Icon name={shortcut.icon} className="size-5 text-brand-700" />
              {shortcut.label}
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  )
}
