import type { IconName } from '../components/Icon'
import type { UserRole } from '../models/auth'
import { t } from '../i18n'

export interface NavItem {
  to: string
  label: string
  icon: IconName
}

const HOME: NavItem = { to: '/', label: t('בית'), icon: 'home' }
const CALENDAR: NavItem = { to: '/calendar', label: t('יומן'), icon: 'calendar' }
const HALL: NavItem = { to: '/hall', label: t('האולם'), icon: 'hall' }
const BOOKINGS: NavItem = { to: '/bookings', label: t('הזמנות'), icon: 'bookings' }
/** In full where there is room; a player's desktop header is already full, so there it is the short one. */
const MY_BOOKINGS: NavItem = { ...BOOKINGS, label: t('ההזמנות שלי') }
const TEAMS: NavItem = { to: '/teams', label: t('קבוצות'), icon: 'teams' }
const STATS: NavItem = { to: '/stats', label: t('סטטיסטיקה'), icon: 'stats' }
const SCHEDULE: NavItem = { to: '/schedule', label: t('הלו״ז שלי'), icon: 'schedule' }
const INBOX: NavItem = { to: '/inbox', label: t('הודעות'), icon: 'mail' }
const COURTS: NavItem = { to: '/courts', label: t('מגרשים'), icon: 'courts' }
const PROFILE: NavItem = { to: '/profile', label: t('פרופיל'), icon: 'profile' }
const PRIVACY: NavItem = { to: '/privacy', label: t('מדיניות הפרטיות'), icon: 'privacy' }

const MANAGEMENT: NavItem[] = [
  { to: '/admin/payments', label: t('תשלומים'), icon: 'payments' },
  { to: '/admin/utilization', label: t('דוח ניצולת'), icon: 'utilization' },
  { to: '/admin/users', label: t('ניהול משתמשים'), icon: 'users' },
  { to: '/admin/audit', label: t('יומן ביקורת'), icon: 'audit' },
  { to: '/admin/settings', label: t('הגדרות'), icon: 'settings' },
]

export interface Navigation {
  /** Desktop header links. */
  header: NavItem[]
  /** Desktop header: links grouped under the "manage" button (admin only). */
  management: NavItem[]
  /** Phone bottom bar, without the "more" button. With it there are at most five items. */
  bar: NavItem[]
  /** Phone "more" sheet: every other page this role can open. Empty for visitors, who have no "more" button. */
  more: NavItem[]
}

/** What each role sees in the navigation. The server and the route guards enforce the access itself. */
export function navigationFor(role: UserRole | null): Navigation {
  switch (role) {
    case null: {
      const items = [HOME, CALENDAR, HALL, COURTS]
      return { header: items, management: [], bar: items, more: [] }
    }
    case 'Player':
      return {
        header: [HOME, SCHEDULE, CALENDAR, BOOKINGS, INBOX, HALL, STATS, COURTS],
        management: [],
        bar: [HOME, SCHEDULE, CALENDAR, INBOX],
        more: [MY_BOOKINGS, HALL, COURTS, STATS, PROFILE, PRIVACY],
      }
    case 'Coach':
    case 'Admin': {
      const management = role === 'Admin' ? MANAGEMENT : []
      return {
        header: [HOME, CALENDAR, HALL, BOOKINGS, TEAMS, STATS, COURTS],
        management,
        bar: [HOME, CALENDAR, BOOKINGS, TEAMS],
        more: [HALL, COURTS, STATS, ...management, PROFILE, PRIVACY],
      }
    }
  }
}

/** True when `pathname` is the item's page or a page below it (`/teams/1` is in "teams"); home matches only itself. */
export const isInSection = (item: NavItem, pathname: string): boolean =>
  pathname === item.to || (item.to !== '/' && pathname.startsWith(`${item.to}/`))
