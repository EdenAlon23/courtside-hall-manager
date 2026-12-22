import { useRef, type ReactNode } from 'react'
import { Link, NavLink, useLocation } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import { usePageChange } from '../hooks/usePageChange'
import type { UserRole } from '../models/auth'
import { pageTitle } from '../utils/pageTitle'
import { ROLE_LABELS } from '../utils/roles'
import { BallIcon } from './BallLoader'
import { ServerWakeBanner } from './ServerWakeBanner'
import { CourtBackdrop } from './CourtBackdrop'
import { getLang, t } from '../i18n'
import { LanguageToggle } from './LanguageToggle'

interface NavItem {
  to: string
  label: string
  icon: string
  roles?: UserRole[]
  /** Shown only to visitors who are not logged in (the logo already links home). */
  guestOnly?: boolean
  /** Hidden from the phone bottom bar for logged-in users, to keep it at five items or fewer. */
  desktopOnlyWhenLoggedIn?: boolean
}

const NAV_ITEMS: NavItem[] = [
  { to: '/', label: t('בית'), icon: '🏠', guestOnly: true },
  { to: '/calendar', label: t('יומן'), icon: '📅' },
  { to: '/hall', label: t('האולם'), icon: '🏟️', desktopOnlyWhenLoggedIn: true },
  { to: '/bookings', label: t('הזמנות'), icon: '📋', roles: ['Admin', 'Coach'] },
  { to: '/teams', label: t('קבוצות'), icon: '👥', roles: ['Admin', 'Coach'] },
  { to: '/stats', label: t('סטטיסטיקה'), icon: '📊', roles: ['Admin', 'Coach', 'Player'] },
  { to: '/schedule', label: t('הלו״ז שלי'), icon: '🗓️', roles: ['Player'] },
  { to: '/inbox', label: t('הודעות'), icon: '✉️', roles: ['Player'] },
  { to: '/courts', label: t('מגרשים'), icon: '🏀', desktopOnlyWhenLoggedIn: true },
  { to: '/admin/payments', label: t('תשלומים'), icon: '💰', roles: ['Admin'] },
  { to: '/admin/settings', label: t('הגדרות'), icon: '⚙️', roles: ['Admin'] },
  { to: '/admin/audit', label: t('יומן ביקורת'), icon: '🛡️', roles: ['Admin'], desktopOnlyWhenLoggedIn: true },
]

/** Mobile-first layout: bottom navigation on phones, inline nav in the header from lg (1024px) up: the admin has 8 links, which overflow a tablet. */
export function AppShell({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth()
  const { pathname } = useLocation()
  const mainRef = useRef<HTMLElement>(null)
  usePageChange(mainRef)
  const items = NAV_ITEMS.filter((item) => (!item.guestOnly || !user) && (!item.roles || (user && item.roles.includes(user.role))))

  return (
    <div className="relative isolate flex min-h-dvh flex-col pb-16 lg:pb-0">
      <CourtBackdrop />
      <header className="sticky top-0 z-20 border-b border-snow/5 bg-night/75 text-snow backdrop-blur-md">
        <div className="mx-auto flex max-w-5xl items-center gap-3 px-4 py-3">
          <Link to="/" className="group flex items-center gap-2">
            <BallIcon className="size-8 drop-shadow-[0_0_10px_rgb(249_115_22/0.55)] transition-transform duration-500 group-hover:rotate-180" />
            <span className="font-display text-lg font-black tracking-tight">
              Court<span className="text-brand-500">side</span>
            </span>
          </Link>
          <nav aria-label={t('ניווט ראשי')} className="ms-3 hidden lg:flex">
            {items.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) =>
                  `whitespace-nowrap rounded-lg px-2 py-1.5 text-sm transition ${isActive ? 'bg-brand-600/20 text-brand-300 shadow-[inset_0_-2px_0_var(--color-brand-500)]' : 'text-slate-600 hover:bg-snow/10 hover:text-snow'}`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
          <div className="ms-auto flex items-center gap-1 text-sm sm:gap-2">
            <LanguageToggle />
            {user ? (
              <>
                <Link
                  to="/profile"
                  aria-label={t('הפרופיל שלי: {name}', { name: user.fullName })}
                  className="rounded-lg px-2 py-1.5 hover:bg-snow/10 hover:text-snow"
                >
                  {/* Two short lines: the admin has nine links, and a long name must not push them onto a second row. */}
                  <span className="hidden max-w-28 text-xs leading-tight lg:block">
                    <span className="block truncate">{user.fullName}</span>
                    <span className="block truncate text-brand-300">{ROLE_LABELS[user.role]}</span>
                  </span>
                  <span className="lg:hidden">{t('פרופיל')}</span>
                </Link>
                <button type="button" onClick={() => void logout()} className="whitespace-nowrap rounded-lg px-2 py-1.5 hover:bg-snow/10">
                  {t('יציאה')}
                </button>
              </>
            ) : (
              <Link to="/login" className="rounded-lg bg-brand-600 px-3 py-1.5 font-semibold hover:bg-brand-500">
                {t('כניסה')}
              </Link>
            )}
          </div>
        </div>
      </header>

      <ServerWakeBanner />
      <main
        ref={mainRef}
        tabIndex={-1}
        aria-label={pageTitle(pathname) ?? undefined}
        className="mx-auto w-full max-w-5xl flex-1 px-4 py-6 outline-none sm:py-8"
      >
        {children}
      </main>

      <footer className="hidden px-4 py-6 text-center text-xs text-slate-500 lg:block">
        {t('פרויקט גמר · קורס LLM')} ·{' '}
        <a className="underline hover:text-brand-600" href="https://github.com/EdenAlon23/courtside-hall-manager">
          {t('קוד מקור ב-GitHub')}
        </a>{' '}
        ·{' '}
        <a className="underline hover:text-brand-600" href={getLang() === 'he' ? 'https://eden-alon.com/he/' : 'https://eden-alon.com/'}>
          {t('האתר של עדן אלון')}
        </a>{' '}
        ·{' '}
        <Link className="underline hover:text-brand-600" to="/privacy">
          {t('מדיניות הפרטיות')}
        </Link>
      </footer>

      <nav
        aria-label={t('ניווט תחתון')}
        className="fixed inset-x-0 bottom-0 z-20 flex border-t border-snow/5 bg-night/85 pb-[env(safe-area-inset-bottom)] backdrop-blur-md lg:hidden"
      >
        {items
          .filter((item) => !user || !item.desktopOnlyWhenLoggedIn)
          .map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) =>
                `flex min-h-14 flex-1 flex-col items-center justify-center text-xs transition ${isActive ? 'font-bold text-brand-700 [&>span]:scale-110 [&>span]:drop-shadow-[0_0_8px_rgb(249_115_22/0.7)]' : 'text-slate-500'}`
              }
            >
              <span aria-hidden="true" className="text-lg transition-transform">
                {item.icon}
              </span>
              {item.label}
            </NavLink>
          ))}
      </nav>
    </div>
  )
}
