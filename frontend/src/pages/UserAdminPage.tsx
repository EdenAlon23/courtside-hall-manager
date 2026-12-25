import { useState } from 'react'
import { BallLoader } from '../components/BallLoader'
import { Button } from '../components/Button'
import { FormAlert } from '../components/FormAlert'
import { FormField } from '../components/FormField'
import { PlayerConnectDialog } from '../components/PlayerConnectDialog'
import { PlayerDisconnectDialog } from '../components/PlayerDisconnectDialog'
import { RoleChangeDialog } from '../components/RoleChangeDialog'
import { StatusChangeDialog } from '../components/StatusChangeDialog'
import { useAuth } from '../hooks/useAuth'
import { useMediaQuery } from '../hooks/useMediaQuery'
import { useAdminUsers, useConnectPlayer, useDisconnectPlayer, useSetUserActive, useSetUserRole } from '../hooks/useUserAdmin'
import type { UserRole } from '../models/auth'
import { isSharedDemoAccount } from '../models/auth'
import type { AdminUser } from '../models/userAdmin'
import { roleLabel } from '../utils/roles'
import { t } from '../i18n'

const ROLE_OPTIONS: UserRole[] = ['Admin', 'Coach', 'Player']

/** True for an account the row's own actions must not touch: the admin's own row, or a shared demo login (contract rule). */
function isProtected(row: AdminUser, currentUserId: string | undefined): boolean {
  return row.id === currentUserId || (row.isSharedDemo ?? false)
}

/** The short reason the contract asks for next to a protected row's actions. */
function protectedReason(row: AdminUser, currentUserId: string | undefined): string {
  return row.id === currentUserId ? t('זה החשבון שלך') : t('חשבון דמו משותף')
}

/** Admin only (route guard). Story A2 (roles, activation) and the safe form of A4 (connecting a player's card). */
export function UserAdminPage() {
  const { user } = useAuth()
  const isDemo = user ? isSharedDemoAccount(user) : false
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const list = useAdminUsers(search, page, !isDemo)
  const totalPages = list.data ? Math.max(1, Math.ceil(list.data.totalCount / list.data.pageSize)) : 1
  // Below `sm` the table would need sideways scrolling to reach the actions; a card per user shows everything at once
  // instead. Only one of the two is ever rendered, so assistive tech (and `getByRole`/`getByText` in tests) never sees both.
  const isNarrow = useMediaQuery('(max-width: 639px)')

  const setRole = useSetUserRole()
  const setActive = useSetUserActive()
  const connectPlayer = useConnectPlayer()
  const disconnectPlayer = useDisconnectPlayer()

  const [roleChange, setRoleChange] = useState<{ user: AdminUser; role: UserRole } | null>(null)
  const [statusChange, setStatusChange] = useState<{ user: AdminUser; isActive: boolean } | null>(null)
  const [connecting, setConnecting] = useState<AdminUser | null>(null)
  const [disconnecting, setDisconnecting] = useState<AdminUser | null>(null)

  return (
    <div className="space-y-6">
      <header className="space-y-1">
        <h1 className="text-2xl font-black sm:text-3xl">{t('ניהול משתמשים')}</h1>
      </header>

      {isDemo ? (
        <p role="note" className="rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-950 ring-1 ring-amber-200">
          {t('המסך הזה מציג פרטים אישיים של משתמשים אמיתיים, ולכן הוא סגור בחשבון הדמו המשותף.')}
        </p>
      ) : (
        <>
          <div className="max-w-xs">
            <FormField
              label={t('חיפוש')}
              type="search"
              placeholder={t('לפי שם או אימייל')}
              value={search}
              onChange={(e) => {
                setSearch(e.target.value)
                setPage(1)
              }}
            />
          </div>

          <FormAlert error={list.error} />
          {list.isPending ? <BallLoader label={t('טוען משתמשים…')} /> : null}

          {list.data && list.data.items.length === 0 ? <p className="text-sm text-slate-500">{t('לא נמצאו משתמשים.')}</p> : null}

          {list.data && list.data.items.length > 0 ? (
            isNarrow ? (
              <ul className="space-y-3" aria-label={t('רשימת משתמשים')}>
                {list.data.items.map((row) => (
                  <UserCard
                    key={row.id}
                    row={row}
                    protectedRow={isProtected(row, user?.id)}
                    protectedReasonText={protectedReason(row, user?.id)}
                    onRequestRoleChange={(role) => setRoleChange({ user: row, role })}
                    onRequestStatusChange={() => setStatusChange({ user: row, isActive: !row.isActive })}
                    onConnect={() => setConnecting(row)}
                    onDisconnect={() => setDisconnecting(row)}
                  />
                ))}
              </ul>
            ) : (
              <div className="card -mx-4 overflow-x-auto rounded-none ring-1 ring-slate-200 sm:mx-0 sm:rounded-2xl">
                <table className="w-full min-w-[48rem] text-sm">
                  <thead className="text-xs text-slate-500">
                    <tr>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('שם')}
                      </th>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('אימייל')}
                      </th>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('טלפון')}
                      </th>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('תפקיד')}
                      </th>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('סטטוס')}
                      </th>
                      <th scope="col" className="p-3 text-start font-medium">
                        {t('כרטיס שחקן')}
                      </th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {list.data.items.map((row) => {
                      const protectedRow = isProtected(row, user?.id)
                      return (
                        <tr key={row.id} className="align-top">
                          <td className="p-3 font-semibold">{row.fullName}</td>
                          <td className="p-3">
                            <span dir="ltr">{row.email}</span>
                          </td>
                          <td className="p-3">
                            <span dir="ltr">{row.phone ?? '—'}</span>
                          </td>
                          <td className="p-3">
                            {protectedRow ? (
                              <div>
                                <p>{roleLabel(row.role)}</p>
                                <p className="text-xs text-slate-500">{protectedReason(row, user?.id)}</p>
                              </div>
                            ) : (
                              <RoleControl key={row.role} row={row} onRequestChange={(role) => setRoleChange({ user: row, role })} />
                            )}
                          </td>
                          <td className="p-3">
                            <StatusSection
                              row={row}
                              protectedRow={protectedRow}
                              onRequestChange={() => setStatusChange({ user: row, isActive: !row.isActive })}
                            />
                          </td>
                          <td className="p-3">
                            <PlayerSection
                              row={row}
                              protectedRow={protectedRow}
                              onConnect={() => setConnecting(row)}
                              onDisconnect={() => setDisconnecting(row)}
                            />
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            )
          ) : null}

          {list.data && totalPages > 1 ? (
            <div className="flex items-center justify-between">
              <Button variant="ghost" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                {t('הקודם')}
              </Button>
              <span className="text-sm text-slate-500">{t('עמוד {page} מתוך {total}', { page, total: totalPages })}</span>
              <Button variant="ghost" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>
                {t('הבא')}
              </Button>
            </div>
          ) : null}
        </>
      )}

      {roleChange ? (
        <RoleChangeDialog
          user={roleChange.user}
          newRole={roleChange.role}
          isSaving={setRole.isPending}
          error={setRole.error}
          onConfirm={() =>
            setRole.mutate(
              { id: roleChange.user.id, role: roleChange.role },
              { onSuccess: () => setRoleChange(null) },
            )
          }
          onClose={() => {
            setRole.reset()
            setRoleChange(null)
          }}
        />
      ) : null}

      {statusChange ? (
        <StatusChangeDialog
          user={statusChange.user}
          nextActive={statusChange.isActive}
          isSaving={setActive.isPending}
          error={setActive.error}
          onConfirm={() =>
            setActive.mutate(
              { id: statusChange.user.id, isActive: statusChange.isActive },
              { onSuccess: () => setStatusChange(null) },
            )
          }
          onClose={() => {
            setActive.reset()
            setStatusChange(null)
          }}
        />
      ) : null}

      {connecting ? (
        <PlayerConnectDialog
          user={connecting}
          isSaving={connectPlayer.isPending}
          error={connectPlayer.error}
          onConnect={(playerId) =>
            connectPlayer.mutate({ id: connecting.id, playerId }, { onSuccess: () => setConnecting(null) })
          }
          onClose={() => {
            connectPlayer.reset()
            setConnecting(null)
          }}
        />
      ) : null}

      {disconnecting ? (
        <PlayerDisconnectDialog
          user={disconnecting}
          isSaving={disconnectPlayer.isPending}
          error={disconnectPlayer.error}
          onConfirm={() => disconnectPlayer.mutate(disconnecting.id, { onSuccess: () => setDisconnecting(null) })}
          onClose={() => {
            disconnectPlayer.reset()
            setDisconnecting(null)
          }}
        />
      ) : null}
    </div>
  )
}

/**
 * The role `<select>` only changes what is selected; moving through it with arrow keys must never itself open the
 * confirmation dialog (WCAG 3.2.2, no unexpected context change from input). A separate button - enabled only once
 * the selection actually differs from the saved role - opens the confirmation.
 *
 * The caller mounts this with `key={row.role}` (see below), so the pending selection resets to the saved role
 * whenever that role actually changes on the server, without an effect synchronizing it back.
 */
function RoleControl({ row, onRequestChange }: { row: AdminUser; onRequestChange: (role: UserRole) => void }) {
  const [pending, setPending] = useState<UserRole>(row.role)
  const changed = pending !== row.role

  return (
    <div className="flex flex-wrap items-center gap-2">
      <label>
        <span className="sr-only">{t('תפקיד של {name}', { name: row.fullName })}</span>
        <select
          value={pending}
          onChange={(e) => setPending(e.target.value as UserRole)}
          className="min-h-9 rounded-lg border border-slate-300 bg-white px-2 py-1.5 outline-none focus-visible:ring-2 focus-visible:ring-brand-500"
        >
          {ROLE_OPTIONS.map((role) => (
            <option key={role} value={role}>
              {roleLabel(role)}
            </option>
          ))}
        </select>
      </label>
      <Button variant="secondary" disabled={!changed} onClick={() => onRequestChange(pending)}>
        {t('עדכון תפקיד')}
      </Button>
    </div>
  )
}

function StatusSection({
  row,
  protectedRow,
  onRequestChange,
}: {
  row: AdminUser
  protectedRow: boolean
  onRequestChange: () => void
}) {
  return (
    <div className="flex flex-col items-start gap-1">
      <span className={row.isActive ? 'font-semibold text-emerald-700' : 'font-semibold text-slate-500'}>
        {row.isActive ? t('פעיל') : t('לא פעיל')}
      </span>
      {protectedRow ? null : (
        <Button variant={row.isActive ? 'ghost' : 'secondary'} onClick={onRequestChange}>
          {row.isActive ? t('השבתה') : t('הפעלה')}
        </Button>
      )}
    </div>
  )
}

function PlayerSection({
  row,
  protectedRow,
  onConnect,
  onDisconnect,
}: {
  row: AdminUser
  protectedRow: boolean
  onConnect: () => void
  onDisconnect: () => void
}) {
  if (row.role !== 'Player') return <span className="text-slate-400">—</span>
  if (protectedRow) {
    return row.player ? <PlayerSummary player={row.player} /> : <span className="text-slate-400">{t('לא מחובר')}</span>
  }
  if (row.player) {
    return (
      <div className="space-y-1">
        <PlayerSummary player={row.player} />
        <Button variant="ghost" onClick={onDisconnect}>
          {t('ניתוק')}
        </Button>
      </div>
    )
  }
  return (
    <Button variant="secondary" onClick={onConnect}>
      {t('חיבור לכרטיס שחקן')}
    </Button>
  )
}

function PlayerSummary({ player }: { player: NonNullable<AdminUser['player']> }) {
  return (
    <p>
      <span className="font-semibold">{player.fullName}</span>
      {player.teamNames.length > 0 ? <span className="block text-xs text-slate-500">{player.teamNames.join(', ')}</span> : null}
    </p>
  )
}

interface UserCardProps {
  row: AdminUser
  protectedRow: boolean
  protectedReasonText: string
  onRequestRoleChange: (role: UserRole) => void
  onRequestStatusChange: () => void
  onConnect: () => void
  onDisconnect: () => void
}

/** The narrow-viewport equivalent of a table row: every field and action is directly visible, nothing scrolls sideways. */
function UserCard({ row, protectedRow, protectedReasonText, onRequestRoleChange, onRequestStatusChange, onConnect, onDisconnect }: UserCardProps) {
  return (
    <li className="card space-y-3 rounded-2xl p-4 ring-1 ring-slate-200">
      <div>
        <p className="font-semibold [overflow-wrap:anywhere]">{row.fullName}</p>
        <p className="text-sm text-slate-500 [overflow-wrap:anywhere]">
          <span dir="ltr">{row.email}</span>
        </p>
        {row.phone ? (
          <p className="text-sm text-slate-500">
            <span dir="ltr">{row.phone}</span>
          </p>
        ) : null}
      </div>

      {protectedRow ? (
        <p className="text-sm text-slate-500">
          {roleLabel(row.role)} · {protectedReasonText}
        </p>
      ) : (
        <div>
          <p className="mb-1 text-xs font-medium text-slate-500">{t('תפקיד')}</p>
          <RoleControl key={row.role} row={row} onRequestChange={onRequestRoleChange} />
        </div>
      )}

      <div>
        <p className="mb-1 text-xs font-medium text-slate-500">{t('סטטוס')}</p>
        <StatusSection row={row} protectedRow={protectedRow} onRequestChange={onRequestStatusChange} />
      </div>

      <div>
        <p className="mb-1 text-xs font-medium text-slate-500">{t('כרטיס שחקן')}</p>
        <PlayerSection row={row} protectedRow={protectedRow} onConnect={onConnect} onDisconnect={onDisconnect} />
      </div>
    </li>
  )
}
