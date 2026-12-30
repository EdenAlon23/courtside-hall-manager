import { useRef, type ReactNode } from 'react'
import { Link, NavLink, useLocation } from 'react-router'
import { useAuth } from '../hooks/useAuth'
import { usePageChange } from '../hooks/usePageChange'
import { useHomeSummary } from '../hooks/useHome'
import { navigationFor } from '../utils/navigation'
import { pageTitle } from '../utils/pageTitle'
import { ROLE_LABELS } from '../utils/roles'
import { BallIcon } from './BallLoader'
import { ServerWakeBanner } from './ServerWakeBanner'
import { CourtBackdrop } from './CourtBackdrop'
import { getLang, t } from '../i18n'
import { LanguageToggle } from './LanguageToggle'
import { BottomBar } from './nav/BottomBar'
import { ManagementMenu } from './nav/ManagementMenu'
import { UnreadBadge } from './nav/UnreadBadge'

/** Mobile-first layout: bottom navigation on phones, inline nav in the header from lg (1024px) up. */
export function AppShell({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth()
  const { pathname } = useLocation()
  const mainRef = useRef<HTMLElement>(null)
  usePageChange(mainRef, user !== null)
  const navigation = navigationFor(user?.role ?? null)
  // Only players have an inbox, so only they need the unread count on every page.
  const home = useHomeSummary(user?.id, { enabled: user?.role === 'Player', poll: true })
  const unread = home.data?.unreadMessages ?? 0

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
            {navigation.header.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) =>
                  `whitespace-nowrap rounded-lg px-2 py-1.5 text-sm transition ${isActive ? 'bg-brand-600/20 text-brand-300 shadow-[inset_0_-2px_0_var(--color-brand-500)]' : 'text-slate-600 hover:bg-snow/10 hover:text-snow'}`
                }
              >
                {item.label}
                {item.to === '/inbox' ? <UnreadBadge count={unread} className="ms-1 inline-grid" /> : null}
              </NavLink>
            ))}
            {navigation.management.length > 0 ? <ManagementMenu items={navigation.management} /> : null}
          </nav>
          <div className="ms-auto flex items-center gap-1 text-sm sm:gap-2">
            <LanguageToggle />
            {user ? (
              <>
                <Link
                  to="/profile"
                  className="rounded-lg px-2 py-1.5 hover:bg-snow/10 hover:text-snow"
                >
                  <span className="sr-only">{t('הפרופיל שלי')}: </span>
                  {/* Two short lines: a long name must not push them onto a second row. */}
                  <span className="hidden max-w-28 text-xs leading-tight lg:block">
                    <span className="block truncate">{user.fullName}</span>
                    <span className="block truncate text-brand-300">{ROLE_LABELS[user.role]}</span>
                  </span>
                  <span className="lg:hidden">
                    {t('פרופיל')}
                    <span className="sr-only"> {user.fullName}</span>
                  </span>
                </Link>
                <button type="button" onClick={() => void logout()} className="whitespace-nowrap rounded-lg px-2 py-1.5 hover:bg-snow/10">
                  {t('יציאה')}
                </button>
              </>
            ) : (
              <Link to="/login" className="rounded-lg bg-brand-600 px-3 py-1.5 font-semibold hover:bg-brand-800">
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
        aria-label={pageTitle(pathname, user !== null) ?? undefined}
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

      <BottomBar navigation={navigation} unread={unread} onSignOut={() => void logout()} />
    </div>
  )
}
