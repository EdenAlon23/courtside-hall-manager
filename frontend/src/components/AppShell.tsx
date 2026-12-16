import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import type { UserRole } from '../models/auth'
import { ROLE_LABELS } from '../utils/roles'
import { BallIcon } from './BallLoader'
import { ServerWakeBanner } from './ServerWakeBanner'
import { CourtBackdrop } from './CourtBackdrop'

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
  { to: '/', label: 'בית', icon: '🏠', guestOnly: true },
  { to: '/calendar', label: 'יומן', icon: '📅' },
  { to: '/hall', label: 'האולם', icon: '🏟️', desktopOnlyWhenLoggedIn: true },
  { to: '/bookings', label: 'הזמנות', icon: '📋', roles: ['Admin', 'Coach'] },
  { to: '/teams', label: 'קבוצות', icon: '👥', roles: ['Admin', 'Coach'] },
  { to: '/schedule', label: 'הלו״ז שלי', icon: '🗓️', roles: ['Player'] },
  { to: '/inbox', label: 'הודעות', icon: '✉️', roles: ['Player'] },
  { to: '/courts', label: 'מגרשים', icon: '🏀', desktopOnlyWhenLoggedIn: true },
  { to: '/admin/payments', label: 'תשלומים', icon: '💰', roles: ['Admin'] },
  { to: '/admin/settings', label: 'הגדרות', icon: '⚙️', roles: ['Admin'] },
]

/** Mobile-first layout: bottom navigation on phones, inline nav in the header from sm and up. */
export function AppShell({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth()
  const items = NAV_ITEMS.filter((item) => (!item.guestOnly || !user) && (!item.roles || (user && item.roles.includes(user.role))))

  return (
    <div className="relative isolate flex min-h-dvh flex-col pb-16 sm:pb-0">
      <CourtBackdrop />
      <header className="sticky top-0 z-20 border-b border-snow/5 bg-night/75 text-snow backdrop-blur-md">
        <div className="mx-auto flex max-w-5xl items-center gap-3 px-4 py-3">
          <Link to="/" className="group flex items-center gap-2">
            <BallIcon className="size-8 drop-shadow-[0_0_10px_rgb(249_115_22/0.55)] transition-transform duration-500 group-hover:rotate-180" />
            <span className="font-display text-lg font-black tracking-tight">
              Court<span className="text-brand-500">side</span>
            </span>
          </Link>
          <nav aria-label="ניווט ראשי" className="ms-6 hidden gap-1 sm:flex">
            {items.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) =>
                  `rounded-lg px-3 py-1.5 text-sm transition ${isActive ? 'bg-brand-600/20 text-brand-300 shadow-[inset_0_-2px_0_var(--color-brand-500)]' : 'text-slate-600 hover:bg-snow/10 hover:text-snow'}`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
          <div className="ms-auto flex items-center gap-3 text-sm">
            {user ? (
              <>
                <Link
                  to="/profile"
                  aria-label={`הפרופיל שלי: ${user.fullName}`}
                  className="rounded-lg px-2 py-1.5 hover:bg-snow/10 hover:text-snow"
                >
                  <span className="hidden sm:inline">
                    {user.fullName} · <span className="text-brand-300">{ROLE_LABELS[user.role]}</span>
                  </span>
                  <span className="sm:hidden">פרופיל</span>
                </Link>
                <button type="button" onClick={() => void logout()} className="rounded-lg px-3 py-1.5 hover:bg-snow/10">
                  יציאה
                </button>
              </>
            ) : (
              <Link to="/login" className="rounded-lg bg-brand-600 px-3 py-1.5 font-semibold hover:bg-brand-500">
                כניסה
              </Link>
            )}
          </div>
        </div>
      </header>

      <ServerWakeBanner />
      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-6 sm:py-8">{children}</main>

      <footer className="hidden px-4 py-6 text-center text-xs text-slate-500 sm:block">
        פרויקט גמר · קורס LLM ·{' '}
        <a className="underline hover:text-brand-600" href="https://github.com/EdenAlon23/courtside-hall-manager">
          קוד מקור ב-GitHub
        </a>
      </footer>

      <nav
        aria-label="ניווט תחתון"
        className="fixed inset-x-0 bottom-0 z-20 flex border-t border-snow/5 bg-night/85 pb-[env(safe-area-inset-bottom)] backdrop-blur-md sm:hidden"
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
