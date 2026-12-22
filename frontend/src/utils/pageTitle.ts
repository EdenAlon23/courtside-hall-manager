import { matchPath } from 'react-router'
import { t } from '../i18n'

const PAGE_TITLES: [path: string, title: string][] = [
  ['/login', t('כניסה')],
  ['/register', t('הרשמה')],
  ['/privacy', t('מדיניות פרטיות')],
  ['/calendar', t('יומן האולם')],
  ['/hall', t('האולם')],
  ['/courts', t('מגרשים')],
  ['/bookings', t('הזמנות')],
  ['/teams', t('קבוצות')],
  ['/teams/:id', t('פרטי קבוצה')],
  ['/stats', t('סטטיסטיקה')],
  ['/schedule', t('הלו״ז שלי')],
  ['/inbox', t('הודעות')],
  ['/profile', t('הפרופיל שלי')],
  ['/admin/payments', t('תשלומים פתוחים')],
  ['/admin/utilization', t('דוח ניצולת')],
  ['/admin/settings', t('הגדרות אולם')],
  ['/admin/audit', t('יומן ביקורת')],
  ['/admin/users', t('ניהול משתמשים')],
]

/** The name of the page at this path, or null for the home page. */
export function pageTitle(pathname: string): string | null {
  if (pathname === '/') return null
  return PAGE_TITLES.find(([path]) => matchPath(path, pathname))?.[1] ?? t('הדף לא נמצא')
}

/** The browser tab title: the page name first, because that is the part that differs between tabs. */
export function documentTitle(pathname: string): string {
  const page = pageTitle(pathname)
  return page ? `${page} · Courtside` : t('Courtside · ניהול אולם כדורסל')
}
