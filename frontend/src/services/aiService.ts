import type { AiMessageDraft, AiQuota, BookingProposal, DraftMessageRequest } from '../models/ai'
import { ApiError, apiRequest } from './apiClient'
import { t } from '../i18n'

/**
 * The assistant only proposes. A booking is created later by the regular bookingService.create,
 * after the user has seen the price and pressed confirm (BR-08).
 */
export const aiService = {
  parseBooking: (text: string) => apiRequest<BookingProposal>('POST', '/ai/booking/parse', { body: { text } }),
  draftMessage: (request: DraftMessageRequest) => apiRequest<AiMessageDraft>('POST', '/ai/messages/draft', { body: request }),
  quota: () => apiRequest<AiQuota>('GET', '/ai/quota'),
}

/** Hebrew text for the two failures the UI degrades on: quota used up (429) and model unavailable (503). */
export function describeAiError(error: unknown): string | null {
  if (!error) return null
  if (error instanceof ApiError) {
    if (error.status === 429) return t('נגמרה המכסה היומית של העוזר החכם. אפשר להמשיך עם הטופס הרגיל.')
    if (error.status === 503) return t('העוזר החכם לא זמין כרגע. אפשר להמשיך עם הטופס הרגיל.')
    if (error.status === 400) return t('כתבו בין 3 ל-500 תווים.')
  }
  return t('משהו השתבש. אפשר להמשיך עם הטופס הרגיל.')
}
