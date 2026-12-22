import type { UserRole } from '../models/auth'
import type { AdminUser } from '../models/userAdmin'
import { roleLabel } from '../utils/roles'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { Modal } from './Modal'
import { t } from '../i18n'

interface RoleChangeDialogProps {
  user: AdminUser
  newRole: UserRole
  isSaving: boolean
  error: unknown
  onConfirm: () => void
  onClose: () => void
}

/**
 * Confirms a role change before it happens (contract: "ask for confirmation first and say what happens").
 * Also warns about the server's side effect of rule 2: leaving `Player` disconnects the player card.
 */
export function RoleChangeDialog({ user, newRole, isSaving, error, onConfirm, onClose }: RoleChangeDialogProps) {
  const willDisconnect = user.role === 'Player' && newRole !== 'Player' && Boolean(user.player)
  return (
    <Modal title={t('עדכון תפקיד')} onClose={onClose}>
      <div className="space-y-4">
        <p>
          {t('לשנות את התפקיד של {name} מ{from} ל{to}?', {
            name: user.fullName,
            from: roleLabel(user.role),
            to: roleLabel(newRole),
          })}
        </p>
        <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {t('המשתמש/ת יתנתק/תתנתק מההתחברות הנוכחית.')}
          {willDisconnect ? ` ${t('החיבור לכרטיס השחקן יתנתק גם הוא.')}` : ''}
        </p>
        <FormAlert error={error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button isLoading={isSaving} onClick={onConfirm}>
            {t('אישור השינוי')}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
