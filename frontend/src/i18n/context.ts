import { createContext, useContext } from 'react'
import type { Lang } from './index'

export interface I18nContextValue {
  lang: Lang
  setLang: (lang: Lang) => void
}

export const I18nContext = createContext<I18nContextValue>({ lang: 'he', setLang: () => undefined })

export const useI18n = (): I18nContextValue => useContext(I18nContext)
