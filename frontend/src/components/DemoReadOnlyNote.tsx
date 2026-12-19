import { t } from '../i18n'

/**
 * Shown to the shared demo admin on hall-wide admin pages. The server refuses those changes for demo logins (their
 * passwords are public), so the page explains it up front instead of failing on save.
 */
export function DemoReadOnlyNote() {
  return (
    <p role="note" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
      {t('בחשבון הדמו אפשר לצפות בהגדרות האולם והמגרשים, אבל לא לשנות אותן, כי החשבון משותף לכל המבקרים.')}
    </p>
  )
}
