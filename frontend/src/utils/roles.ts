import type { UserRole } from '../models/auth'
import { t } from '../i18n'

export const ROLE_LABELS: Record<UserRole, string> = {
  Admin: t('מנהל אולם'),
  Coach: t('מאמן'),
  Player: t('שחקן'),
}
