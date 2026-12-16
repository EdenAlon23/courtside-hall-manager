import type { BookingAlternative, BookingStatus, CourtArea, IsoDate, LocalDateTime } from './booking'

/** Mirrors Courtside.Core.Dtos.AiQuotaDto. IsLiveModel is false while the rule-based fallback answers (no API key). */
export interface AiQuota {
  used: number
  limit: number
  isLiveModel: boolean
}

/** Mirrors BookingPreviewDto: what the booking would be if confirmed. Nothing is saved yet. */
export interface BookingPreview {
  courtId: string
  courtName: string
  area: CourtArea
  teamId: string | null
  teamName: string | null
  startLocal: LocalDateTime
  endLocal: LocalDateTime
  durationMinutes: number
  price: number
  initialStatus: BookingStatus
  isAvailable: boolean
  alternatives: BookingAlternative[]
}

/** Mirrors BookingProposalDto. */
export interface BookingProposal {
  isComplete: boolean
  clarificationQuestion: string | null
  courtId: string | null
  teamId: string | null
  date: IsoDate | null
  startTime: string | null
  durationMinutes: number | null
  confidence: number
  preview: BookingPreview | null
  issues: string[]
  quota: AiQuota
}

/** Mirrors Courtside.Core.Enums.MessageTone. */
export type MessageTone = 'Friendly' | 'Formal'

export interface DraftMessageRequest {
  teamId: string | null
  intent: string
  tone: MessageTone
}

export interface AiMessageDraft {
  subject: string | null
  body: string
  quota: AiQuota
}
