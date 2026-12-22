import { useI18n } from '../i18n/context'

/**
 * Switches between Hebrew (RTL) and English (LTR). Each option is labeled in its own language, so someone who can't
 * read the current one still finds theirs; `lang` on each label lets screen readers pronounce it correctly.
 * The accessible name starts with the visible text, so voice control finds the button by what is written on it (WCAG 2.5.3).
 */
export function LanguageToggle() {
  const { lang, setLang } = useI18n()
  const next = lang === 'he' ? 'en' : 'he'
  return (
    <button
      type="button"
      onClick={() => setLang(next)}
      className="rounded-lg px-2 py-1.5 font-semibold ring-1 ring-snow/20 hover:bg-snow/10"
      aria-label={next === 'en' ? 'EN: Switch to English' : 'עב: מעבר לעברית'}
    >
      <span lang={next}>{next === 'en' ? 'EN' : 'עב'}</span>
    </button>
  )
}
