import { useCallback, useLayoutEffect, useMemo, type ReactNode } from 'react'
import { applyLang, getLang, type Lang } from './index'
import { I18nContext } from './context'

/**
 * Exposes the current language and a switcher. Switching saves the choice and reloads the page: labels, Zod messages
 * and Intl formats are computed when modules load, so a reload is the one way to guarantee nothing is left in the old
 * language. It is a rare action, and the data reloads from the server either way.
 */
export function I18nProvider({ children }: { children: ReactNode }) {
  const lang = getLang()

  useLayoutEffect(() => {
    applyLang(lang)
  }, [lang])

  const setLang = useCallback(
    (next: Lang) => {
      if (next === lang) return
      applyLang(next)
      window.location.reload()
    },
    [lang],
  )

  const value = useMemo(() => ({ lang, setLang }), [lang, setLang])
  return <I18nContext value={value}>{children}</I18nContext>
}
