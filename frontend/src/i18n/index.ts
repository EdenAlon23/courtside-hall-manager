import { en } from './en'

/**
 * Minimal gettext-style i18n. Hebrew is the source language: UI text is written in Hebrew and wrapped in `t()`,
 * and `en.ts` maps each Hebrew string to English. Why not keys like "booking.title"? The code stays readable in the
 * language the product is designed in, and `i18n.test.ts` scans the sources to make sure every Hebrew string has an
 * English entry, so a missing translation fails CI instead of showing up in production.
 */
export type Lang = 'he' | 'en'

export const LANGS: Lang[] = ['he', 'en']
const STORAGE_KEY = 'cs_lang'

function initialLang(): Lang {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (saved === 'he' || saved === 'en') return saved
  } catch {
    // Storage can be blocked (private mode); fall back to Hebrew.
  }
  return 'he'
}

let currentLang: Lang = initialLang()

// Set <html lang dir> as soon as the bundle runs, before React renders, so an English visitor never sees an RTL flash.
if (typeof document !== 'undefined') {
  document.documentElement.lang = currentLang
  document.documentElement.dir = currentLang === 'he' ? 'rtl' : 'ltr'
}

export const getLang = (): Lang => currentLang

/** BCP 47 locale for Intl formatting. en-GB writes "Wednesday 16 December", the order Israeli readers expect. */
export const intlLocale = (): string => (currentLang === 'he' ? 'he-IL' : 'en-GB')

export const dirOf = (lang: Lang): 'rtl' | 'ltr' => (lang === 'he' ? 'rtl' : 'ltr')

/** Saves the language and updates <html lang dir>; `t()` uses it from the next page load (see I18nProvider). */
export function applyLang(lang: Lang): void {
  currentLang = lang
  try {
    localStorage.setItem(STORAGE_KEY, lang)
  } catch {
    // Not fatal: the choice just won't survive a reload.
  }
  document.documentElement.lang = lang
  document.documentElement.dir = dirOf(lang)
}

/**
 * Translates a Hebrew source string. `{name}` placeholders are filled from `vars` in both languages.
 * An unknown string falls back to the Hebrew text (never a blank), which the completeness test catches in CI.
 */
export function t(source: string, vars?: Record<string, string | number>): string {
  const text = currentLang === 'he' ? source : (en[source] ?? source)
  if (!vars) return text
  return text.replace(/\{(\w+)\}/g, (match, name: string) => (name in vars ? String(vars[name]) : match))
}
