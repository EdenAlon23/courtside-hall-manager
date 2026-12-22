import type { AdminUser } from '../models/userAdmin'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { Modal } from './Modal'
import { t } from '../i18n'

interface StatusChangeDialogProps {
  user: AdminUser
  /** The status the admin is about to set. */
  nextActive: boolean
  isSaving: boolean
  error: unknown
  onConfirm: () => void
  onClose: () => void
}

/** Confirms activating or deactivating an account, and says what happens, per the contract. */
export function StatusChangeDialog({ user, nextActive, isSaving, error, onConfirm, onClose }: StatusChangeDialogProps) {
  return (
    <Modal title={nextActive ? t('הפעלת משתמש') : t('השבתת משתמש')} onClose={onClose}>
      <div className="space-y-4">
        <p>
          {nextActive
            ? t('להפעיל מחדש את {name}?', { name: user.fullName })
            : t('להשבית את {name}?', { name: user.fullName })}
        </p>
        <p className="rounded-xl bg-amber-50 p-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {nextActive
            ? t('המשתמש/ת יוכל/תוכל להתחבר שוב.')
            : t('המשתמש/ת יתנתק/תתנתק מההתחברות הנוכחית, ולא יוכל/תוכל להתחבר מחדש.')}
        </p>
        <FormAlert error={error} />
        <div className="flex justify-end gap-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button variant={nextActive ? 'primary' : 'danger'} isLoading={isSaving} onClick={onConfirm}>
            {nextActive ? t('הפעלה') : t('השבתה')}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
