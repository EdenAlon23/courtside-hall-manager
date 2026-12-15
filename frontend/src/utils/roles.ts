import type { UserRole } from '../models/auth'

export const ROLE_LABELS: Record<UserRole, string> = {
  Admin: 'מנהל אולם',
  Coach: 'מאמן',
  Player: 'שחקן',
}
