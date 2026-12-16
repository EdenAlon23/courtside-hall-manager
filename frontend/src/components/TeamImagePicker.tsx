import { useRef, useState, type ChangeEvent } from 'react'
import { useDeleteTeamImage, useSetTeamImage, useTeam } from '../hooks/useTeams'
import type { TeamDetails } from '../models/team'
import { ACCEPTED_IMAGE_TYPES, resizeImage } from '../utils/resizeImage'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { TeamAvatar } from './TeamAvatar'
import { t } from '../i18n'

/** Pick, replace or remove the team image. The photo is shrunk in the browser (and its metadata dropped) before upload. */
export function TeamImagePicker({ team: initial }: { team: TeamDetails }) {
  // The dialog holds a snapshot of the team; read the live one so a new upload shows right away.
  const team = useTeam(initial.id).data ?? initial
  const input = useRef<HTMLInputElement>(null)
  const setImage = useSetTeamImage(team.id)
  const deleteImage = useDeleteTeamImage(team.id)
  const [localError, setLocalError] = useState<string | null>(null)
  const busy = setImage.isPending || deleteImage.isPending

  const onPick = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    e.target.value = '' // picking the same file again should fire change again
    if (!file) return
    setLocalError(null)
    if (!(ACCEPTED_IMAGE_TYPES as readonly string[]).includes(file.type)) {
      setLocalError(t('אפשר להעלות תמונה מסוג PNG, JPEG או WebP.'))
      return
    }
    try {
      setImage.mutate(await resizeImage(file))
    } catch {
      setLocalError(t('לא הצלחנו לקרוא את התמונה. נסו קובץ אחר.'))
    }
  }

  return (
    <fieldset className="space-y-2">
      <legend className="text-sm font-medium">{t('תמונת הקבוצה')}</legend>
      <div className="flex items-center gap-3">
        <TeamAvatar team={team} className="size-16" />
        <div className="flex flex-wrap gap-2">
          <Button
            variant="secondary"
            className="text-sm"
            isLoading={setImage.isPending}
            disabled={busy}
            onClick={() => input.current?.click()}
          >
            {team.imageUpdatedAt ? t('החלפת תמונה') : t('העלאת תמונה')}
          </Button>
          {team.imageUpdatedAt ? (
            <Button variant="ghost" className="text-sm" disabled={busy} onClick={() => deleteImage.mutate()}>
              {t('הסרה')}
            </Button>
          ) : null}
        </div>
        <input
          ref={input}
          type="file"
          accept={ACCEPTED_IMAGE_TYPES.join(',')}
          className="sr-only"
          tabIndex={-1}
          aria-hidden="true"
          onChange={(e) => void onPick(e)}
        />
      </div>
      {localError ? (
        <p role="alert" className="text-sm text-red-700">
          {localError}
        </p>
      ) : (
        <FormAlert error={setImage.error ?? deleteImage.error} />
      )}
      <p className="text-xs text-slate-500">{t('לוגו או תמונה קבוצתית. התמונה מוקטנת לפני ההעלאה, ופרטי מיקום מהטלפון לא נשמרים.')}</p>
    </fieldset>
  )
}
