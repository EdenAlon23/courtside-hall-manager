import type { ReactNode } from 'react'
import { Link, NavLink } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import type { UserRole } from '../models/auth'
import { ROLE_LABELS } from '../utils/roles'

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
    <div className="flex min-h-dvh flex-col pb-16 sm:pb-0">
      <header className="bg-ink text-white">
        <div className="mx-auto flex max-w-5xl items-center gap-3 px-4 py-3">
          <Link to="/" className="flex items-center gap-2">
            <img src="/favicon.svg" alt="" className="size-8" />
            <span className="text-lg font-extrabold tracking-tight">Courtside</span>
          </Link>
          <nav aria-label="ניווט ראשי" className="ms-6 hidden gap-1 sm:flex">
            {items.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) => `rounded-lg px-3 py-1.5 text-sm ${isActive ? 'bg-white/15' : 'hover:bg-white/10'}`}
              >
                {item.label}
              </NavLink>
            ))}
          </nav>
          <div className="ms-auto flex items-center gap-3 text-sm">
            {user ? (
              <>
                <span className="hidden sm:inline">
                  {user.fullName} · <span className="text-brand-100">{ROLE_LABELS[user.role]}</span>
                </span>
                <button type="button" onClick={() => void logout()} className="rounded-lg px-3 py-1.5 hover:bg-white/10">
                  יציאה
                </button>
              </>
            ) : (
              <Link to="/login" className="rounded-lg bg-brand-600 px-3 py-1.5 font-semibold hover:bg-brand-700">
                כניסה
              </Link>
            )}
          </div>
        </div>
      </header>

      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-6 sm:py-8">{children}</main>

      <footer className="hidden px-4 py-6 text-center text-xs text-slate-500 sm:block">
        פרויקט גמר · קורס LLM ·{' '}
        <a className="underline hover:text-brand-600" href="https://github.com/EdenAlon23/courtside-hall-manager">
          קוד מקור ב-GitHub
        </a>
      </footer>

      <nav aria-label="ניווט תחתון" className="fixed inset-x-0 bottom-0 z-10 flex border-t border-slate-200 bg-white sm:hidden">
        {items
          .filter((item) => !user || !item.desktopOnlyWhenLoggedIn)
          .map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) =>
                `flex min-h-14 flex-1 flex-col items-center justify-center text-xs ${isActive ? 'font-bold text-brand-700' : 'text-slate-600'}`
              }
            >
              <span aria-hidden="true" className="text-lg">
                {item.icon}
              </span>
              {item.label}
            </NavLink>
          ))}
      </nav>
    </div>
  )
}
