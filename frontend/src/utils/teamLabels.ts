import type { DeliveryStatus, MemberRole, NotificationChannel, RsvpStatus, TeamEventType } from '../models/team'

export const MEMBER_ROLE_LABELS: Record<MemberRole, string> = { Player: 'שחקן', Captain: 'קפטן' }

export const EVENT_TYPE_LABELS: Record<TeamEventType, string> = { Practice: 'אימון', Game: 'משחק', Other: 'אחר' }

export const RSVP_LABELS: Record<RsvpStatus, string> = { Going: 'מגיע/ה', NotGoing: 'לא מגיע/ה', Maybe: 'אולי' }

export const RSVP_STYLES: Record<RsvpStatus | 'None', string> = {
  Going: 'bg-emerald-100 text-emerald-800',
  NotGoing: 'bg-red-100 text-red-800',
  Maybe: 'bg-amber-100 text-amber-900',
  None: 'bg-slate-100 text-slate-600',
}

export const CHANNEL_LABELS: Record<NotificationChannel, string> = {
  InApp: 'באפליקציה',
  Sms: 'SMS',
  WhatsApp: 'WhatsApp',
  Email: 'אימייל',
}

export const DELIVERY_LABELS: Record<DeliveryStatus, string> = {
  Queued: 'בתור',
  Sending: 'נשלח כעת',
  Sent: 'נשלח',
  Delivered: 'התקבל',
  Failed: 'נכשל',
  Skipped: 'דולג',
}

export const DELIVERY_STYLES: Record<DeliveryStatus, string> = {
  Queued: 'bg-slate-100 text-slate-700',
  Sending: 'bg-sky-100 text-sky-800',
  Sent: 'bg-sky-100 text-sky-800',
  Delivered: 'bg-emerald-100 text-emerald-800',
  Failed: 'bg-red-100 text-red-800',
  Skipped: 'bg-amber-100 text-amber-900',
}

export const TEAM_COLORS = ['#F97316', '#2563EB', '#16A34A', '#DC2626', '#9333EA', '#0891B2', '#CA8A04', '#DB2777'] as const
