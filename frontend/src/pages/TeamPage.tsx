import { TeamAvatar } from '../components/TeamAvatar'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { Button } from '../components/Button'
import { EventCard } from '../components/EventCard'
import { EventFormDialog } from '../components/EventFormDialog'
import { MessageComposerDialog, type MessageDraft } from '../components/MessageComposerDialog'
import { Modal } from '../components/Modal'
import { PlayerCard } from '../components/PlayerCard'
import { PlayerFormDialog } from '../components/PlayerFormDialog'
import { RecipientsDialog } from '../components/RecipientsDialog'
import { RsvpListDialog } from '../components/RsvpListDialog'
import { TeamFormDialog } from '../components/TeamFormDialog'
import { useAuth } from '../hooks/useAuth'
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

type Tab = 'roster' | 'events' | 'messages'

const TABS: { key: Tab; label: string }[] = [
  { key: 'roster', label: 'סגל' },
  { key: 'events', label: 'אירועים' },
  { key: 'messages', label: 'הודעות' },
]

type Dialog =
  | { kind: 'editTeam' }
  | { kind: 'player'; player: RosterEntry | null }
  | { kind: 'removePlayer'; player: RosterEntry }
  | { kind: 'event'; event: TeamEvent | null }
  | { kind: 'rsvps'; event: TeamEvent }
  | { kind: 'compose'; draft: MessageDraft | null }
  | { kind: 'recipients'; message: Message }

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
  const coaches = useCoaches(isAdmin)
  const [tab, setTab] = useState<Tab>('roster')
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [now] = useState(() => Date.now())

  const saveTeam = useSaveTeam()
  const addPlayer = useAddPlayer()
  const updatePlayer = useUpdatePlayer()
  const removePlayer = useRemovePlayer()
  const saveEvent = useSaveEvent()
  const cancelEvent = useCancelEvent()
  const send = useSendMessage()

  const open = (next: Dialog) => {
    for (const mutation of [saveTeam, addPlayer, updatePlayer, removePlayer, saveEvent, send]) mutation.reset()
    setDialog(next)
  }
  const close = () => setDialog(null)

  if (team.isPending) return <BallLoader label="טוען…" />
  if (team.isError || !team.data) {
    return (
      <div className="space-y-3">
        <p className="text-red-700">הקבוצה לא נמצאה או שאין לך גישה אליה.</p>
        <Link className="text-brand-700 underline" to="/teams">
          חזרה לקבוצות
        </Link>
      </div>
    )
  }

  const current = team.data
  const players = roster.data ?? []

  /** Pre-fills a message addressed only to players who have not answered yet. */
  const remind = async (event: TeamEvent) => {
    const rows = await eventService.rsvps(event.id).catch(() => [])
    const pending = rows.filter((r) => r.status === null).map((r) => r.playerId)
    open({
      kind: 'compose',
      draft: {
        subject: `תזכורת: ${event.title}`,
        body: `היי, עדיין לא ענית אם תגיע/י ל${event.title} ב${formatDayHeading(dateOf(event.startLocal))} בשעה ${timeOf(event.startLocal)}. נא לעדכן באפליקציה. תודה!`,
        playerIds: pending.length > 0 ? pending : null,
      },
    })
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center gap-3">
        <TeamAvatar team={current} className="size-14" />
        <div className="min-w-0 flex-1">
          <Link to="/teams" className="text-sm text-slate-500 hover:underline">
            קבוצות ›
          </Link>
          <h1 className="text-2xl font-extrabold break-words">{current.name}</h1>
          <p className="text-sm text-slate-600">
            {current.ageGroup ? `${current.ageGroup} · ` : ''}מאמן: {current.coachName} · {current.playerCount} שחקנים
          </p>
        </div>
        {canManage ? (
          <Button variant="secondary" onClick={() => open({ kind: 'editTeam' })}>
            עריכת קבוצה
          </Button>
        ) : null}
      </div>

      <div role="tablist" aria-label="אזורי הקבוצה" className="grid grid-cols-3 gap-1 rounded-2xl bg-slate-100 p-1">
        {TABS.map((t) => (
          <button
            key={t.key}
            type="button"
            role="tab"
            aria-selected={tab === t.key}
            onClick={() => setTab(t.key)}
            className="min-h-11 rounded-xl text-sm font-semibold text-slate-600 transition aria-selected:bg-brand-600/20 aria-selected:text-brand-300 aria-selected:shadow-[inset_0_-2px_0_var(--color-brand-500)]"
          >
            {t.label}
          </button>
        ))}
      </div>

      {tab === 'roster' ? (
        <section className="space-y-3" aria-label="סגל">
          {canManage ? (
            <div className="flex justify-end">
              <Button onClick={() => open({ kind: 'player', player: null })}>+ הוספת שחקן</Button>
            </div>
          ) : null}
          {roster.isPending && canManage ? <BallLoader label="טוען סגל…" /> : null}
          {canManage && players.length === 0 && !roster.isPending ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">אין עדיין שחקנים בקבוצה.</p>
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

      {tab === 'events' ? (
        <section className="space-y-3" aria-label="אירועים">
          {canManage ? (
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-sm text-slate-600">אימונים נוצרים אוטומטית מהזמנת מגרש. כאן מוסיפים משחקים ואירועים אחרים.</p>
              <Button onClick={() => open({ kind: 'event', event: null })}>+ אירוע חדש</Button>
            </div>
          ) : null}
          {events.isPending ? <BallLoader label="טוען אירועים…" /> : null}
          {events.data?.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">אין אירועים ב-60 הימים הקרובים.</p>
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
        <section className="space-y-3" aria-label="הודעות">
          {canManage ? (
            <div className="flex justify-end">
              <Button onClick={() => open({ kind: 'compose', draft: null })} disabled={players.length === 0}>
                ✉️ הודעה חדשה
              </Button>
            </div>
          ) : null}
          {messages.isPending ? <BallLoader label="טוען הודעות…" /> : null}
          {messages.data?.length === 0 ? (
            <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">עדיין לא נשלחו הודעות לקבוצה.</p>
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
                    {message.delivery.delivered} התקבלו
                  </span>
                  {message.delivery.queued + message.delivery.sent > 0 ? (
                    <span className="rounded-full bg-sky-100 px-2 py-0.5 font-semibold text-sky-800">
                      {message.delivery.queued + message.delivery.sent} בדרך
                    </span>
                  ) : null}
                  {message.delivery.skipped > 0 ? (
                    <span className="rounded-full bg-amber-100 px-2 py-0.5 font-semibold text-amber-900">
                      {message.delivery.skipped} דולגו
                    </span>
                  ) : null}
                  {message.delivery.failed > 0 ? (
                    <span className="rounded-full bg-red-100 px-2 py-0.5 font-semibold text-red-800">{message.delivery.failed} נכשלו</span>
                  ) : null}
                  <Button variant="ghost" className="ms-auto" onClick={() => open({ kind: 'recipients', message })}>
                    פירוט משלוח
                  </Button>
                </div>
              </li>
            ))}
          </ul>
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

      {dialog?.kind === 'removePlayer' ? (
        <Modal title={`להסיר את ${dialog.player.fullName}?`} onClose={close}>
          <p className="text-sm text-slate-600">השחקן יוסר מהקבוצה הזאת בלבד. הפרטים שלו וההיסטוריה נשמרים.</p>
          <div className="flex justify-end gap-2">
            <Button variant="ghost" onClick={close}>
              ביטול
            </Button>
            <Button
              variant="danger"
              isLoading={removePlayer.isPending}
              onClick={() => removePlayer.mutate({ teamId: current.id, playerId: dialog.player.playerId }, { onSuccess: close })}
            >
              הסרה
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
