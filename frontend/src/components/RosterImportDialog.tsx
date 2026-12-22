import { Fragment, useRef, useState, type ChangeEvent } from 'react'
import { Link } from 'react-router'
import { useImportRoster } from '../hooks/useTeams'
import type { ImportField, ImportResult } from '../models/rosterImport'
import { ApiError } from '../services/apiClient'
import { downloadCsv } from '../utils/download'
import { rosterTemplateRows } from '../utils/rosterImportTemplate'
import { BallLoader } from './BallLoader'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { Modal } from './Modal'
import { t } from '../i18n'

interface RosterImportDialogProps {
  teamId: string
  onImported: (count: number) => void
  onClose: () => void
}

/** At most 64 KB, per the contract. Checked on the client so a huge file never has to reach the server to be rejected. */
const MAX_FILE_BYTES = 64 * 1024

const FIELD_LABELS: Record<ImportField, string> = {
  fullName: t('שם מלא'),
  phone: t('טלפון'),
  jerseyNumber: t('מספר חולצה'),
  email: t('אימייל'),
  birthDate: t('תאריך לידה'),
  guardianName: t('שם הורה'),
  guardianPhone: t('טלפון הורה'),
}

/** Every row of the dry run (or the save) has no error. `totalRows` guards the odd case of an empty result. */
function allRowsValid(result: ImportResult): boolean {
  return result.totalRows > 0 && result.rows.every((row) => row.errors.length === 0)
}

/** A 400 on the file itself (wrong format, too big, missing column…) carries its message under the `file` key. */
function FileError({ error, id }: { error: unknown; id?: string }) {
  const fileMessage = error instanceof ApiError && error.status === 400 ? error.fieldErrors.file?.[0] : undefined
  if (fileMessage)
    return (
      <p id={id} role="alert" className="text-sm text-red-700">
        {fileMessage}
      </p>
    )
  return <FormAlert error={error} />
}

/**
 * "Import from file": download a template, pick a CSV, see a dry-run table at once, then import once every row is
 * fine and the coach has confirmed the privacy notice. All-or-nothing on the server, so a corrected re-upload never
 * creates duplicates (see the roster-import contract).
 */
export function RosterImportDialog({ teamId, onImported, onClose }: RosterImportDialogProps) {
  const inputRef = useRef<HTMLInputElement>(null)
  const check = useImportRoster()
  const save = useImportRoster()
  const [file, setFile] = useState<File | null>(null)
  const [result, setResult] = useState<ImportResult | null>(null)
  const [sizeError, setSizeError] = useState<string | null>(null)
  const [privacyNoticeGiven, setPrivacyNoticeGiven] = useState(false)
  const busy = check.isPending || save.isPending

  const onPick = (e: ChangeEvent<HTMLInputElement>) => {
    const picked = e.target.files?.[0]
    e.target.value = '' // picking the same file again should fire change again
    if (!picked) return
    setFile(picked)
    setResult(null)
    check.reset()
    if (picked.size > MAX_FILE_BYTES) {
      setSizeError(t('הקובץ גדול מדי (עד 64KB).'))
      return
    }
    setSizeError(null)
    check.mutate({ teamId, file: picked, privacyNoticeGiven: false, dryRun: true }, { onSuccess: setResult })
  }

  const submit = () => {
    if (!file) return
    save.mutate(
      { teamId, file, privacyNoticeGiven: true, dryRun: false },
      {
        onSuccess: (saved) => {
          setResult(saved)
          if (saved.saved) onImported(saved.importedCount)
        },
      },
    )
  }

  const canImport = result !== null && allRowsValid(result) && privacyNoticeGiven && !busy
  const fileHintId = 'roster-import-file-hint'
  const fileErrorId = 'roster-import-file-error'
  const hasFileError = Boolean(sizeError) || check.isError

  return (
    <Modal title={t('ייבוא שחקנים מקובץ')} onClose={onClose}>
      <div className="space-y-4">
        <FormAlert error={save.error} />
        <section className="space-y-2 rounded-xl bg-slate-50 p-3 text-sm">
          <p>{t('אפשר להתחיל מתבנית עם שמות העמודות הנכונים ושורת דוגמה אחת.')}</p>
          <Button
            variant="secondary"
            className="text-sm"
            onClick={() => downloadCsv(rosterTemplateRows(), 'roster-template.csv')}
          >
            {t('הורדת תבנית')}
          </Button>
        </section>

        <div className="space-y-2">
          <div className="flex flex-wrap items-center gap-2">
            <Button
              variant="secondary"
              className="text-sm"
              disabled={busy}
              aria-describedby={hasFileError ? `${fileHintId} ${fileErrorId}` : fileHintId}
              onClick={() => inputRef.current?.click()}
            >
              {t('בחירת קובץ')}
            </Button>
            {file ? <span className="text-sm text-slate-600">{file.name}</span> : null}
          </div>
          <input
            ref={inputRef}
            type="file"
            accept=".csv,text/csv"
            aria-label={t('בחירת קובץ CSV')}
            className="sr-only"
            tabIndex={-1}
            aria-hidden="true"
            onChange={onPick}
          />
          <p id={fileHintId} className="text-xs text-slate-500">
            {t('קובץ CSV בקידוד UTF-8, עד 64KB ועד 100 שחקנים.')}
          </p>
        </div>

        {sizeError ? (
          <p id={fileErrorId} role="alert" className="text-sm text-red-700">
            {sizeError}
          </p>
        ) : null}
        {check.isPending ? <BallLoader label={t('בודק את הקובץ…')} /> : null}
        {check.isError ? <FileError error={check.error} id={fileErrorId} /> : null}
        {!file && !sizeError ? <p className="text-sm text-slate-600">{t('בחרו קובץ כדי להתחיל.')}</p> : null}

        {result ? (
          <div className="space-y-2">
            <p role="status" className="text-sm font-medium">
              {t('{valid} מתוך {total} שורות תקינות', { valid: result.validRows, total: result.totalRows })}
            </p>
            <div className="overflow-x-auto">
              <table className="w-full text-xs sm:text-sm">
                <caption className="sr-only">{t('תוצאות הבדיקה')}</caption>
                <thead>
                  <tr className="text-start text-xs text-slate-500">
                    <th scope="col" className="px-1 sm:px-2 py-1 text-start font-medium">
                      {t('שורה')}
                    </th>
                    <th scope="col" className="px-1 sm:px-2 py-1 text-start font-medium">
                      {t('שם מלא')}
                    </th>
                    <th scope="col" className="px-1 sm:px-2 py-1 text-start font-medium">
                      {t('טלפון')}
                    </th>
                    <th scope="col" className="px-1 sm:px-2 py-1 text-start font-medium">
                      {t('מספר חולצה')}
                    </th>
                    <th scope="col" className="px-1 sm:px-2 py-1 text-start font-medium">
                      {t('סטטוס')}
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {result.rows.map((row) => (
                    <Fragment key={row.line}>
                      <tr>
                        <td className="px-1 sm:px-2 py-2 tabular-nums">{row.line}</td>
                        <td className="px-1 sm:px-2 py-2">{row.fullName}</td>
                        <td className="px-1 sm:px-2 py-2">
                          <span dir="ltr">{row.phone}</span>
                        </td>
                        <td className="px-1 sm:px-2 py-2 tabular-nums">{row.jerseyNumber ?? '–'}</td>
                        <td className="px-1 sm:px-2 py-2">
                          {row.errors.length === 0 ? (
                            <span className="whitespace-nowrap rounded-full bg-emerald-100 px-1.5 py-0.5 text-xs font-semibold text-emerald-800">
                              {t('תקין')}
                            </span>
                          ) : (
                            <span className="whitespace-nowrap rounded-full bg-red-100 px-1.5 py-0.5 text-xs font-semibold text-red-800">
                              {t('לא תקין')}
                            </span>
                          )}
                        </td>
                      </tr>
                      {row.errors.length > 0 ? (
                        <tr>
                          <td colSpan={5} className="px-1 sm:px-2 pb-2 text-xs text-red-800">
                            <ul className="space-y-0.5">
                              {row.errors.map((error, i) => (
                                <li key={i}>{`${FIELD_LABELS[error.field]}: ${error.message}`}</li>
                              ))}
                            </ul>
                          </td>
                        </tr>
                      ) : null}
                    </Fragment>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        ) : null}

        <p className="text-xs text-slate-500">
          {t('שחקנים שיובאו מתחילים בלי הסכמה להודעות SMS/WhatsApp. את ההסכמה מסמנים אחר כך בכרטיס של כל שחקן.')}
        </p>

        <label className="flex items-start gap-2 text-sm">
          <input
            type="checkbox"
            className="mt-0.5 size-5 accent-brand-600"
            checked={privacyNoticeGiven}
            onChange={(e) => setPrivacyNoticeGiven(e.target.checked)}
          />
          <span>
            {t('השחקן (או ההורה, אם השחקן קטין) יודע שהפרטים שלו נשמרים במערכת כדי לנהל את הקבוצה, ושאפשר לבקש לתקן או למחוק אותם.')}{' '}
            <Link to="/privacy" target="_blank" className="text-brand-700 underline">
              {t('מדיניות הפרטיות')}
            </Link>
          </span>
        </label>

        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button disabled={!canImport} isLoading={save.isPending} onClick={submit}>
            {t('ייבוא לקבוצה')}
          </Button>
        </div>
      </div>
    </Modal>
  )
}
