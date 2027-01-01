import type { UserRole } from '../models/auth'
import { t } from '../i18n'

/** Coaches and admins: they book for teams, in series and with the AI box. */
export const isStaff = (role: UserRole | undefined): boolean => role === 'Admin' || role === 'Coach'

export const ROLE_LABELS: Record<UserRole, string> = {
  Admin: t('מנהל אולם'),
  Coach: t('מאמן'),
  Player: t('שחקן'),
}

/**
 * Same labels as `ROLE_LABELS`, but computed at call time rather than at module load. Use this (not the table) in a
 * component that must reflect a language switch within the same page render, instead of relying on the app's usual
 * full reload on switch (see I18nProvider).
 */
export function roleLabel(role: UserRole): string {
  switch (role) {
    case 'Admin':
      return t('מנהל אולם')
    case 'Coach':
      return t('מאמן')
    case 'Player':
      return t('שחקן')
  }
}
