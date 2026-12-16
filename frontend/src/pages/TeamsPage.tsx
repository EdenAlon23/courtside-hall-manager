import { TeamAvatar } from '../components/TeamAvatar'
import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '../components/Button'
import { TeamFormDialog } from '../components/TeamFormDialog'
import { useAuth } from '../hooks/useAuth'
import { useCoaches, useSaveTeam, useTeamList } from '../hooks/useTeams'
import { BallLoader } from '../components/BallLoader'
import { t } from '../i18n'

/** Admin: every team. Coach: the teams they coach. Each card leads to the team's roster, events and messages. */
export function TeamsPage() {
  const { user } = useAuth()
  const isAdmin = user?.role === 'Admin'
  const teams = useTeamList()
  const coaches = useCoaches(isAdmin)
  const save = useSaveTeam()
  const [isCreating, setIsCreating] = useState(false)

  const openCreate = () => {
    save.reset()
    setIsCreating(true)
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-extrabold">{isAdmin ? t('כל הקבוצות') : t('הקבוצות שלי')}</h1>
        <Button onClick={openCreate} disabled={isAdmin && !coaches.data}>
          {t('+ קבוצה חדשה')}
        </Button>
      </div>

      {teams.isPending ? <BallLoader label={t('טוען קבוצות…')} /> : null}
      {teams.isError ? <p className="text-red-700">{t('לא הצלחנו לטעון את הקבוצות.')}</p> : null}
      {teams.data?.length === 0 ? (
        <p className="card rounded-2xl p-6 text-center text-slate-600 ring-1 ring-slate-200">{t('עדיין אין קבוצות. צרו את הראשונה.')}</p>
      ) : null}

      <ul className="grid gap-3 sm:grid-cols-2">
        {teams.data?.map((team) => (
          <li key={team.id}>
            <Link
              to={`/teams/${team.id}`}
              className={`flex items-center gap-3 card rounded-2xl p-4 shadow-sm ring-1 ring-slate-200 hover:ring-brand-500 ${team.isActive ? '' : 'opacity-60'}`}
            >
              <TeamAvatar team={team} className="size-10" />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-bold">{team.name}</span>
                <span className="block text-sm text-slate-600">
                  {team.ageGroup ? `${team.ageGroup} · ` : ''}
                  {t('{count} שחקנים · מאמן: {coach}', { count: team.playerCount, coach: team.coachName })}
                  {team.isActive ? '' : t(' · לא פעילה')}
                </span>
              </span>
              <span aria-hidden="true" className="inline-block text-slate-400 rtl:rotate-180">
                ›
              </span>
            </Link>
          </li>
        ))}
      </ul>

      {isCreating ? (
        <TeamFormDialog
          team={null}
          coaches={isAdmin ? (coaches.data ?? []) : null}
          isSaving={save.isPending}
          error={save.error}
          onSave={(request) => save.mutate({ id: null, request }, { onSuccess: () => setIsCreating(false) })}
          onClose={() => setIsCreating(false)}
        />
      ) : null}
    </div>
  )
}
