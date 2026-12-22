import { useState } from 'react'
import { useAdminPlayerCandidates } from '../hooks/useUserAdmin'
import type { AdminUser } from '../models/userAdmin'
import { ApiError } from '../services/apiClient'
import { BallLoader } from './BallLoader'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { t } from '../i18n'

interface PlayerConnectDialogProps {
  user: AdminUser
  isSaving: boolean
  error: unknown
  onConnect: (playerId: string) => void
  onClose: () => void
}

/**
 * "חיבור לכרטיס שחקן" (story A4): lists cards not yet connected to any account, phone-matches first.
 * The admin is told to check with the player or coach first, because the connection opens the team's schedule and messages.
 */
export function PlayerConnectDialog({ user, isSaving, error, onConnect, onClose }: PlayerConnectDialogProps) {
  const [search, setSearch] = useState('')
  const candidates = useAdminPlayerCandidates(user.id, search)

  return (
    <Modal title={t('חיבור לכרטיס שחקן')} onClose={onClose}>
      <div className="space-y-4">
        <p className="text-sm text-slate-600">
          {t('ודאו מול השחקן/ית או המאמן/ת לפני החיבור: החשבון יראה את לוח הזמנים וההודעות של הקבוצה.')}
        </p>
        <FormField
          label={t('חיפוש לפי שם')}
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder={t('שם השחקן/ית')}
        />
        {/* A 409 here is specific (the card or the account is already connected elsewhere) and the API already
            phrases it in the page's own language/direction, so show it instead of FormAlert's generic 409 text. */}
        {error instanceof ApiError && error.status === 409 ? (
          <p role="alert" className="rounded-xl bg-red-50 px-4 py-3 text-sm text-red-800 ring-1 ring-red-200">
            {error.message}
          </p>
        ) : (
          <FormAlert error={error} />
        )}
        <FormAlert error={candidates.error} />
        {candidates.isPending ? <BallLoader label={t('טוען מועמדים…')} /> : null}
        {candidates.data && candidates.data.length === 0 ? (
          <p className="text-sm text-slate-500">{t('לא נמצאו כרטיסי שחקן פנויים לחיבור.')}</p>
        ) : null}
        {candidates.data && candidates.data.length > 0 ? (
          <ul className="max-h-64 space-y-2 overflow-y-auto">
            {candidates.data.map((candidate) => (
              <li
                key={candidate.playerId}
                className="flex flex-wrap items-center justify-between gap-2 rounded-xl p-3 ring-1 ring-slate-200"
              >
                <div className="min-w-0">
                  <p className="font-semibold">{candidate.fullName}</p>
                  <p className="text-xs text-slate-500">
                    <span dir="ltr">{candidate.phoneMasked}</span>
                    {candidate.phoneMatches ? (
                      <span className="ms-2 font-semibold text-emerald-700">{t('הטלפון תואם לחשבון')}</span>
                    ) : null}
                    {candidate.teamNames.length > 0 ? ` · ${candidate.teamNames.join(', ')}` : ''}
                  </p>
                </div>
                <Button variant="secondary" isLoading={isSaving} onClick={() => onConnect(candidate.playerId)}>
                  {t('חיבור')}
                </Button>
              </li>
            ))}
          </ul>
        ) : null}
        <div className="flex justify-end">
          <Button variant="ghost" onClick={onClose}>
            {t('סגירה')}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
