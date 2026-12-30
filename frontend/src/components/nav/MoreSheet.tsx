import { NavLink } from 'react-router'
import { t } from '../../i18n'
import type { NavItem } from '../../utils/navigation'
import { Button } from '../Button'
import { Icon } from '../Icon'
import { LanguageToggle } from '../LanguageToggle'
import { Modal } from '../Modal'

interface MoreSheetProps {
  items: NavItem[]
  onSignOut: () => void
  onClose: () => void
}

/** Phone only: the pages that do not fit in the bottom bar, plus language and sign out. */
export function MoreSheet({ items, onSignOut, onClose }: MoreSheetProps) {
  return (
    <Modal title={t('עוד')} variant="sheet" onClose={onClose}>
      <nav aria-label={t('עוד דפים')}>
        <ul className="grid grid-cols-2 gap-2">
          {items.map((item) => (
            <li key={item.to}>
              <NavLink
                to={item.to}
                onClick={onClose}
                className={({ isActive }) =>
                  `flex min-h-12 items-center gap-2.5 rounded-xl px-3 py-2 text-sm font-semibold ring-1 transition ${isActive ? 'bg-brand-600/20 text-brand-300 ring-brand-500/60' : 'bg-slate-50 text-slate-800 ring-slate-200 hover:bg-slate-100'}`
                }
              >
                <Icon name={item.icon} />
                {item.label}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <div className="flex flex-wrap items-center gap-2 border-t border-slate-200 pt-4">
        <LanguageToggle />
        <Button
          variant="ghost"
          onClick={() => {
            onClose()
            onSignOut()
          }}
        >
          <Icon name="logout" className="size-5 rtl:-scale-x-100" />
          {t('יציאה')}
        </Button>
        <Button variant="secondary" className="ms-auto" onClick={onClose}>
          {t('סגירה')}
        </Button>
      </div>
    </Modal>
  )
}
