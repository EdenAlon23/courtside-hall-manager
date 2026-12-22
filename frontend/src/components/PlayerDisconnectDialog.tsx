import type { AdminUser } from '../models/userAdmin'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { Modal } from './Modal'
import { t } from '../i18n'

interface PlayerDisconnectDialogProps {
  user: AdminUser
  isSaving: boolean
  error: unknown
  onConfirm: () => void
  onClose: () => void
}

/** Confirms disconnecting a user's player card (contract: "a disconnect button with confirmation"). */
export function PlayerDisconnectDialog({ user, isSaving, error, onConfirm, onClose }: PlayerDisconnectDialogProps) {
  return (
    <Modal title={t('ניתוק מכרטיס שחקן')} onClose={onClose}>
      <div className="space-y-4">
        <p>
          {t('לנתק את {name} מהכרטיס של {player}?', { name: user.fullName, player: user.player?.fullName ?? '' })}
        </p>
        <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {t('החשבון לא יראה עוד את לוח הזמנים וההודעות של הקבוצה.')}
        </p>
        <FormAlert error={error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button variant="danger" isLoading={isSaving} onClick={onConfirm}>
            {t('ניתוק')}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
