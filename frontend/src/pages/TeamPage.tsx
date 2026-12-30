import { TeamAvatar } from '../components/TeamAvatar'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { Button } from '../components/Button'
import { EventCard } from '../components/EventCard'
import { EventFormDialog } from '../components/EventFormDialog'
import { GameFormDialog } from '../components/GameFormDialog'
import { GameLog } from '../components/GameLog'
import { MessageComposerDialog, type MessageDraft } from '../components/MessageComposerDialog'
import { Modal } from '../components/Modal'
import { PlayerCard } from '../components/PlayerCard'
import { PlayerFormDialog } from '../components/PlayerFormDialog'
import { RecipientsDialog } from '../components/RecipientsDialog'
import { RosterImportDialog } from '../components/RosterImportDialog'
import { RsvpListDialog } from '../components/RsvpListDialog'
import { SuccessNotice } from '../components/SuccessNotice'
import { TeamAttendanceReport } from '../components/TeamAttendanceReport'
import { TeamFormDialog } from '../components/TeamFormDialog'
import { useAuth } from '../hooks/useAuth'
import { useDeleteGame, useRecordGame, useTeamGames } from '../hooks/useStats'
import type { TeamGame } from '../models/stats'
import {
  useAddPlayer,
  useCancelEvent,
  useCoaches,
  useRemovePlayer,
  useRoster,
  useSaveEvent,
  useSaveTeam,
  useSendMessage,
  useTeam,
  useTeamEvents,
  useTeamMessages,
  useUpdatePlayer,
} from '../hooks/useTeams'
import type { Message, RosterEntry, TeamEvent } from '../models/team'
import { eventService } from '../services/teamService'
import { formatHallDateTime } from '../utils/dateFormat'
import { dateOf, formatDayHeading, timeOf, todayInHall, utcRangeAround } from '../utils/hallTime'
import { BallLoader } from '../components/BallLoader'
import { moveWithArrows } from '../utils/arrowKeys'
import { PageHeader } from '../components/PageHeader'
import { t } from '../i18n'

type Tab = 'roster' | 'games' | 'events' | 'messages' | 'attendance'

const BASE_TABS: { key: Tab; label: string }[] = [
  { key: 'roster', label: t('סגל') },
  { key: 'games', label: t('משחקים') },
  { key: 'events', label: t('אירועים') },
  { key: 'messages', label: t('הודעות') },
]

/** The "נוכחות" tab only exists for whoever can manage the team (API contract's "Screen" section). */
const ATTENDANCE_TAB: { key: Tab; label: string } = { key: 'attendance', label: t('נוכחות') }

type Dialog =
  | { kind: 'editTeam' }
  | { kind: 'player'; player: RosterEntry | null }
  | { kind: 'removePlayer'; player: RosterEntry }
  | { kind: 'event'; event: TeamEvent | null }
  | { kind: 'rsvps'; event: TeamEvent }
  | { kind: 'compose'; draft: MessageDraft | null }
  | { kind: 'recipients'; message: Message }
  | { kind: 'game' }
  | { kind: 'deleteGame'; game: TeamGame }
  | { kind: 'importRoster' }

/** Team workspace for its coach (or an admin): roster with phones, events with RSVP, and messages with delivery status. */
export function TeamPage() {
  const { id = '' } = useParams()
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const team = useTeam(id)
  const canManage = team.data?.canManage ?? false
  const roster = useRoster(id, canManage)
  const { fromUtc, toUtc } = utcRangeAround(todayInHall(), 60)
  const events = useTeamEvents(id, fromUtc, toUtc)
  const messages = useTeamMessages(id)
  const games = useTeamGames(id)
  const coaches = useCoaches(isAdmin)
  const [tab, setTab] = useState<Tab>('roster')
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [now] = useState(() => Date.now())
  const [importNotice, setImportNotice] = useState<string | null>(null)

  const saveTeam = useSaveTeam()
  const addPlayer = useAddPlayer()
  const updatePlayer = useUpdatePlayer()
  const removePlayer = useRemovePlayer()
  const saveEvent = useSaveEvent()
  const cancelEvent = useCancelEvent()
  const send = useSendMessage()
  const recordGame = useRecordGame(id)
  const deleteGame = useDeleteGame(id)

  const open = (next: Dialog) => {
    for (const mutation of [saveTeam, addPlayer, updatePlayer, removePlayer, saveEvent, send, recordGame, deleteGame]) mutation.reset()
    setDialog(next)
  }
  const close = () => setDialog(null)

  if (team.isPending) return <BallLoader label={t('טוען…')} />
  if (team.isError || !team.data) {
    return (
      <div className="space-y-3">
        <p className="text-red-700">{t('הקבוצה לא נמצאה או שאין לך גישה אליה.')}</p>
        <Link className="text-brand-700 underline" to="/teams">
          {t('חזרה לקבוצות')}
        </Link>
      </div>
    )
  }

  const current = team.data
  const players = roster.data ?? []
  const tabs = canManage ? [...BASE_TABS, ATTENDANCE_TAB] : BASE_TABS

  /** Pre-fills a message addressed only to players who have not answered yet. */
  const remind = async (event: TeamEvent) => {
    const rows = await eventService.rsvps(event.id).catch(() => [])
    const pending = rows.filter((r) => r.status === null).map((r) => r.playerId)
    open({
      kind: 'compose',
      draft: {
        subject: t('תזכורת: {title}', { title: event.title }),
        body: t('היי, עדיין לא ענית אם תגיע/י ל{title} ב{day} בשעה {time}. נא לעדכן באפליקציה. תודה!', {
          title: event.title,
          day: formatDayHeading(dateOf(event.startLocal)),
          time: timeOf(event.startLocal),
        }),
        playerIds: pending.length > 0 ? pending : null,
      },
    })
  }

  return (
    <div className="space-y-5">
      <div className="flex items-start gap-3">
        <TeamAvatar team={current} className="size-14" />
        <div className="min-w-0 flex-1">
          <Link to="/teams" className="text-sm text-slate-500 hover:underline">
            {t('קבוצות ›')}
          </Link>
          <PageHeader
            title={current.name}
            subtitle={
              <>
                {current.ageGroup ? `${current.ageGroup} · ` : ''}
                {t('מאמן: {coach} · {count} שחקנים', { coach: current.coachName, count: current.playerCount })}
              </>
            }
            actions={
              canManage ? (
                <Button variant="secondary" size="sm" onClick={() => open({ kind: 'editTeam' })}>
                  {t('עריכת קבוצה')}
                </Button>
              ) : null
            }
          />
        </div>
      </div>

      <div
        role="tablist"
        aria-label={t('אזורי הקבוצה')}
        className={`grid gap-1 rounded-2xl bg-slate-100 p-1 ${tabs.length === 5 ? 'grid-cols-5' : 'grid-cols-4'}`}
        onKeyDown={moveWithArrows}
      >
        {tabs.map((entry) => (
          <button
            key={entry.key}
            type="button"
            role="tab"
            id={`tab-${entry.key}`}
            aria-selected={tab === entry.key}
            aria-controls={tab === entry.key ? `panel-${entry.key}` : undefined}
            tabIndex={tab === entry.key ? 0 : -1}
            onClick={() => setTab(entry.key)}
            className="min-h-11 rounded-xl text-sm font-semibold text-slate-600 transition aria-selected:bg-brand-600/20 aria-selected:text-brand-300 aria-selected:shadow-[inset_0_-2px_0_var(--color-brand-500)]"
          >
            {entry.label}
          </button>
        ))}
      </div>

      {tab === 'roster' ? (
        <section className="space-y-3" role="tabpanel" id="panel-roster" aria-labelledby="tab-roster">
          {importNotice ? <SuccessNotice key={importNotice} message={importNotice} onClose={() => setImportNotice(null)} /> : null}
          {canManage ? (
            <div className="flex flex-wrap justify-end gap-2">
              <Button variant="secondary" onClick={() => open({ kind: 'importRoster' })}>
                {t('ייבוא מקובץ')}
              </Button>
              <Button onClick={() => open({ kind: 'player', player: null })}>{t('+ הוספת שחקן')}</Button>
            </div>
          ) : null}
          {roster.isPending && canManage ? <BallLoader label={t('טוען סגל…')} /> : null}
          {canManage && players.length === 0 && !roster.isPending ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין עדיין שחקנים בקבוצה.')}</p>
          ) : null}
          <ul className="space-y-2">
            {players.map((player) => (
              <PlayerCard
                key={player.playerId}
                player={player}
                canManage={canManage}
                onEdit={(p) => open({ kind: 'player', player: p })}
                onRemove={(p) => open({ kind: 'removePlayer', player: p })}
              />
            ))}
          </ul>
        </section>
      ) : null}

      {tab === 'games' ? (
        <section className="space-y-3" role="tabpanel" id="panel-games" aria-labelledby="tab-games">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="text-sm text-slate-600">{t('הסטטיסטיקה של כל משחק נכנסת לממוצעים ולהשוואה ל-NBA.')}</p>
            <div className="flex gap-2">
              <Link
                to="/stats"
                className="inline-flex min-h-11 items-center rounded-xl px-4 font-semibold text-cyan-300 hover:bg-slate-100"
              >
                {t('לטבלת השחקנים ›')}
              </Link>
              {canManage ? (
                <Button onClick={() => open({ kind: 'game' })} disabled={players.length === 0}>
                  {t('+ רישום משחק')}
                </Button>
              ) : null}
            </div>
          </div>
          {games.isPending ? <BallLoader label={t('טוען משחקים…')} /> : null}
          {games.data?.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('עדיין לא נרשמו משחקים.')}</p>
          ) : null}
          {games.data ? <GameLog games={games.data} canManage={canManage} onDelete={(game) => open({ kind: 'deleteGame', game })} /> : null}
        </section>
      ) : null}

      {tab === 'events' ? (
        <section className="space-y-3" role="tabpanel" id="panel-events" aria-labelledby="tab-events">
          {canManage ? (
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-sm text-slate-600">{t('אימונים נוצרים אוטומטית מהזמנת מגרש. כאן מוסיפים משחקים ואירועים אחרים.')}</p>
              <Button onClick={() => open({ kind: 'event', event: null })}>{t('+ אירוע חדש')}</Button>
            </div>
          ) : null}
          {events.isPending ? <BallLoader label={t('טוען אירועים…')} /> : null}
          {events.data?.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('אין אירועים ב-60 הימים הקרובים.')}</p>
          ) : null}
          <ul className="space-y-2">
            {events.data?.map((event) => (
              <EventCard
                key={event.id}
                event={event}
                now={now}
                canManage={canManage}
                onShowRsvps={(e) => open({ kind: 'rsvps', event: e })}
                onRemind={(e) => void remind(e)}
                onEdit={(e) => open({ kind: 'event', event: e })}
                onCancel={(e) => cancelEvent.mutate(e.id)}
              />
            ))}
          </ul>
        </section>
      ) : null}

      {tab === 'messages' ? (
        <section className="space-y-3" role="tabpanel" id="panel-messages" aria-labelledby="tab-messages">
          {canManage ? (
            <div className="flex justify-end">
              <Button onClick={() => open({ kind: 'compose', draft: null })} disabled={players.length === 0}>
                {t('✉️ הודעה חדשה')}
              </Button>
            </div>
          ) : null}
          {messages.isPending ? <BallLoader label={t('טוען הודעות…')} /> : null}
          {messages.data?.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('עדיין לא נשלחו הודעות לקבוצה.')}</p>
          ) : null}
          <ul className="space-y-2">
            {messages.data?.map((message) => (
              <li key={message.id} className="space-y-2 card rounded-2xl p-4 shadow-sm ring-1 ring-slate-200">
                <p className="text-xs text-slate-500">
                  {formatHallDateTime(message.createdAt)} · {message.senderName}
                </p>
                {message.subject ? <p className="font-bold">{message.subject}</p> : null}
                <p className="text-sm whitespace-pre-line">{message.body}</p>
                <div className="flex flex-wrap items-center gap-2 text-xs">
                  <span className="rounded-full bg-emerald-100 px-2 py-0.5 font-semibold text-emerald-800">
                    {t('{count} התקבלו', { count: message.delivery.delivered })}
                  </span>
                  {message.delivery.queued + message.delivery.sent > 0 ? (
                    <span className="rounded-full bg-sky-100 px-2 py-0.5 font-semibold text-sky-800">
                      {t('{count} בדרך', { count: message.delivery.queued + message.delivery.sent })}
                    </span>
                  ) : null}
                  {message.delivery.skipped > 0 ? (
                    <span className="rounded-full bg-amber-100 px-2 py-0.5 font-semibold text-amber-900">
                      {t('{count} דולגו', { count: message.delivery.skipped })}
                    </span>
                  ) : null}
                  {message.delivery.failed > 0 ? (
                    <span className="rounded-full bg-red-100 px-2 py-0.5 font-semibold text-red-800">
                      {t('{count} נכשלו', { count: message.delivery.failed })}
                    </span>
                  ) : null}
                  <Button variant="ghost" className="ms-auto" onClick={() => open({ kind: 'recipients', message })}>
                    {t('פירוט משלוח')}
                  </Button>
                </div>
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      {tab === 'attendance' && canManage ? (
        <section role="tabpanel" id="panel-attendance" aria-labelledby="tab-attendance">
          <TeamAttendanceReport teamId={current.id} />
        </section>
      ) : null}

      {dialog?.kind === 'editTeam' ? (
        <TeamFormDialog
          team={current}
          coaches={isAdmin ? (coaches.data ?? []) : null}
          isSaving={saveTeam.isPending}
          error={saveTeam.error}
          onSave={(request) => saveTeam.mutate({ id: current.id, request }, { onSuccess: close })}
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'player' ? (
        <PlayerFormDialog
          player={dialog.player}
          isSaving={addPlayer.isPending || updatePlayer.isPending}
          error={addPlayer.error ?? updatePlayer.error}
          onAdd={(request) => addPlayer.mutate({ teamId: current.id, request }, { onSuccess: close })}
          onUpdate={(details, membership) =>
            dialog.player &&
            updatePlayer.mutate({ teamId: current.id, playerId: dialog.player.playerId, details, membership }, { onSuccess: close })
          }
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'importRoster' ? (
        <RosterImportDialog
          teamId={current.id}
          onImported={(count) => {
            setImportNotice(t('{count} שחקנים נוספו לקבוצה', { count }))
            close()
          }}
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'removePlayer' ? (
        <Modal title={t('להסיר את {name}?', { name: dialog.player.fullName })} onClose={close}>
          <p className="text-sm text-slate-600">{t('השחקן יוסר מהקבוצה. אם הוא לא משויך לקבוצה אחרת ואין לו חשבון באפליקציה, כל הפרטים שלו יימחקו לצמיתות.')}</p>
          <div className="flex justify-end gap-2">
            <Button variant="ghost" onClick={close}>
              {t('ביטול')}
            </Button>
            <Button
              variant="danger"
              isLoading={removePlayer.isPending}
              onClick={() => removePlayer.mutate({ teamId: current.id, playerId: dialog.player.playerId }, { onSuccess: close })}
            >
              {t('הסרה')}
            </Button>
          </div>
        </Modal>
      ) : null}

      {dialog?.kind === 'event' ? (
        <EventFormDialog
          event={dialog.event}
          isSaving={saveEvent.isPending}
          error={saveEvent.error}
          onSave={(request) => saveEvent.mutate({ teamId: current.id, eventId: dialog.event?.id ?? null, request }, { onSuccess: close })}
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'game' ? (
        <GameFormDialog
          roster={players}
          isSaving={recordGame.isPending}
          error={recordGame.error}
          onSave={(request) => recordGame.mutate(request, { onSuccess: close })}
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'deleteGame' ? (
        <Modal title={t('למחוק את המשחק?')} onClose={close}>
          <p className="text-sm text-slate-600">{t('השורות של כל השחקנים במשחק יימחקו, והממוצעים יתעדכנו.')}</p>
          <div className="flex justify-end gap-2">
            <Button variant="ghost" onClick={close}>
              {t('ביטול')}
            </Button>
            <Button
              variant="danger"
              isLoading={deleteGame.isPending}
              onClick={() => deleteGame.mutate(dialog.game.id, { onSuccess: close })}
            >
              {t('מחיקה')}
            </Button>
          </div>
        </Modal>
      ) : null}

      {dialog?.kind === 'rsvps' ? <RsvpListDialog event={dialog.event} onClose={close} /> : null}

      {dialog?.kind === 'compose' ? (
        <MessageComposerDialog
          teamId={current.id}
          teamName={current.name}
          roster={players}
          draft={dialog.draft}
          isSending={send.isPending}
          error={send.error}
          onSend={(request) =>
            send.mutate(request, {
              onSuccess: (message) => {
                setTab('messages')
                setDialog({ kind: 'recipients', message })
              },
            })
          }
          onClose={close}
        />
      ) : null}

      {dialog?.kind === 'recipients' ? <RecipientsDialog message={dialog.message} onClose={close} /> : null}
    </div>
  )
}
