import { useEffect, useId, useRef, useState } from 'react'
import { NavLink, useLocation } from 'react-router'
import { t } from '../../i18n'
import { isInSection, type NavItem } from '../../utils/navigation'
import { Icon } from '../Icon'

/**
 * The admin links under one header button. A disclosure (plain links in a panel), not an ARIA menu: Tab moves through the links,
 * Escape closes and returns focus, and it closes on an outside click, when focus leaves it and on navigation.
 */
export function ManagementMenu({ items }: { items: NavItem[] }) {
  const { pathname } = useLocation()
  // Remembering the page it was opened on closes it on every navigation, including the back button.
  const [openOn, setOpenOn] = useState<string | null>(null)
  const isOpen = openOn === pathname
  const panelId = useId()
  const wrapperRef = useRef<HTMLDivElement>(null)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const isCurrent = items.some((item) => isInSection(item, pathname))

  useEffect(() => {
    if (!isOpen) return
    const onPointerDown = (event: PointerEvent) => {
      if (event.target instanceof Node && !wrapperRef.current?.contains(event.target)) setOpenOn(null)
    }
    document.addEventListener('pointerdown', onPointerDown)
    return () => document.removeEventListener('pointerdown', onPointerDown)
  }, [isOpen])

  return (
    <div
      ref={wrapperRef}
      className="relative"
      onKeyDown={(event) => {
        if (event.key !== 'Escape' || !isOpen) return
        setOpenOn(null)
        buttonRef.current?.focus()
      }}
      onBlur={(event) => {
        if (event.relatedTarget && !event.currentTarget.contains(event.relatedTarget)) setOpenOn(null)
      }}
    >
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={isOpen}
        aria-controls={isOpen ? panelId : undefined}
        aria-current={isCurrent ? 'true' : undefined}
        onClick={() => setOpenOn(isOpen ? null : pathname)}
        className={`flex items-center gap-1 rounded-lg px-2 py-1.5 text-sm whitespace-nowrap transition ${isCurrent ? 'bg-brand-600/20 text-brand-300 shadow-[inset_0_-2px_0_var(--color-brand-500)]' : 'text-slate-600 hover:bg-snow/10 hover:text-snow'}`}
      >
        {t('ניהול')}
        <Icon name="chevronDown" className={`size-3.5 transition-transform ${isOpen ? 'rotate-180' : ''}`} />
      </button>
      {isOpen ? (
        <ul id={panelId} className="absolute start-0 top-full mt-2 w-56 rounded-2xl bg-white p-1.5 shadow-xl ring-1 ring-slate-200">
          {items.map((item) => (
            <li key={item.to}>
              <NavLink
                to={item.to}
                onClick={() => setOpenOn(null)}
                className={({ isActive }) =>
                  `flex min-h-11 items-center gap-3 rounded-xl px-3 text-sm transition ${isActive ? 'bg-brand-600/20 font-bold text-brand-300' : 'text-slate-700 hover:bg-slate-100'}`
                }
              >
                <Icon name={item.icon} />
                {item.label}
              </NavLink>
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  )
}
