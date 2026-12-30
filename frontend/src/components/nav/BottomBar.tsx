import { useState } from 'react'
import { NavLink, useLocation } from 'react-router'
import { t } from '../../i18n'
import { isInSection, type Navigation } from '../../utils/navigation'
import { Icon } from '../Icon'
import { MoreSheet } from './MoreSheet'
import { UnreadBadge } from './UnreadBadge'

const itemClass = (isActive: boolean) =>
  `relative flex min-h-14 min-w-0 flex-1 flex-col items-center justify-center gap-0.5 text-xs transition ${isActive ? 'font-bold text-brand-700 shadow-[inset_0_2px_0_var(--color-brand-500)]' : 'text-slate-500'}`

interface BottomBarProps {
  navigation: Navigation
  unread: number
  onSignOut: () => void
}

/** Phone navigation: at most five items, the last one opening everything else this role can reach. */
export function BottomBar({ navigation, unread, onSignOut }: BottomBarProps) {
  const { pathname } = useLocation()
  const [isMoreOpen, setMoreOpen] = useState(false)
  const isMoreCurrent = navigation.more.some((item) => isInSection(item, pathname))

  return (
    <>
      <nav
        aria-label={t('ניווט תחתון')}
        className="fixed inset-x-0 bottom-0 z-20 flex border-t border-snow/5 bg-night/85 pb-[env(safe-area-inset-bottom)] backdrop-blur-md lg:hidden"
      >
        {navigation.bar.map((item) => (
          <NavLink key={item.to} to={item.to} end={item.to === '/'} className={({ isActive }) => itemClass(isActive)}>
            <Icon name={item.icon} className="size-6" />
            <span>{item.label}</span>
            {item.to === '/inbox' ? <UnreadBadge count={unread} className="absolute top-1 start-[calc(50%+0.25rem)]" /> : null}
          </NavLink>
        ))}
        {navigation.more.length > 0 ? (
          <button
            type="button"
            aria-haspopup="dialog"
            aria-expanded={isMoreOpen}
            aria-current={isMoreCurrent ? 'true' : undefined}
            onClick={() => setMoreOpen(true)}
            className={itemClass(isMoreCurrent)}
          >
            <Icon name="more" className="size-6" />
            <span>{t('עוד')}</span>
          </button>
        ) : null}
      </nav>
      {isMoreOpen ? <MoreSheet items={navigation.more} onSignOut={onSignOut} onClose={() => setMoreOpen(false)} /> : null}
    </>
  )
}
