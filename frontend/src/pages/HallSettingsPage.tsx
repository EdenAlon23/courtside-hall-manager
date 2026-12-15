import { useHallSettings } from '../hooks/useCourts'
import { BallLoader } from '../components/BallLoader'
import { timeRange } from '../utils/hallTime'

const hhmm = (time: string | null) => time?.slice(0, 5) ?? '—'

/** Read-only view for now; editing arrives with the booking rules in S2. */
export function HallSettingsPage() {
  const { data, isPending, isError } = useHallSettings()

  if (isPending) return <BallLoader label="טוען…" />
  if (isError)
    return (
      <p role="alert" className="text-red-700">
        לא הצלחנו לטעון את ההגדרות.
      </p>
    )

  const rows: [string, string][] = [
    ['שם האולם', data.name],
    ['שעות פעילות', timeRange(hhmm(data.openTime), hhmm(data.closeTime))],
    ['יחידת זמן', `${data.slotMinutes} דקות`],
    ['הזמנה מינימלית', `${data.minBookingMinutes} דקות`],
    ['ביטול ללא חיוב עד', `${data.cancellationHours} שעות לפני`],
    ['שעות שיא', `${hhmm(data.peakStart)}–${hhmm(data.peakEnd)}`],
    ['אישור מנהל להזמנות', data.requiresApproval ? 'כן' : 'לא'],
  ]

  return (
    <div className="space-y-6">
      <h1 className="text-2xl font-extrabold">הגדרות אולם</h1>
      <dl className="divide-y divide-slate-200 card rounded-2xl ring-1 ring-slate-200">
        {rows.map(([label, value]) => (
          <div key={label} className="flex justify-between gap-4 px-5 py-3 text-sm">
            <dt className="text-slate-600">{label}</dt>
            <dd className="font-semibold">{value}</dd>
          </div>
        ))}
      </dl>
    </div>
  )
}
