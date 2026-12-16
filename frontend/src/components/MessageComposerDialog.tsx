import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { useDraftMessage } from '../hooks/useAi'
import type { MessageTone } from '../models/ai'
import { describeAiError } from '../services/aiService'
import type { NotificationChannel, RosterEntry, SendMessageRequest } from '../models/team'
import { messageSchema, type MessageForm, type MessageFormInput } from '../schemas/teamSchemas'
import { CHANNEL_LABELS } from '../utils/teamLabels'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { t } from '../i18n'

export interface MessageDraft {
  subject: string
  body: string
  playerIds: string[] | null
}

interface MessageComposerDialogProps {
  teamId: string
  teamName: string
  roster: RosterEntry[]
  draft: MessageDraft | null
  isSending: boolean
  error: unknown
  onSend: (request: SendMessageRequest) => void
  onClose: () => void
}

const CHANNELS: NotificationChannel[] = ['InApp', 'Sms', 'WhatsApp', 'Email']

/**
 * Compose a message to the whole team or chosen players. SMS/WhatsApp/Email go through the simulated provider in the demo;
 * players without consent are shown up front so the coach knows they will only get the in-app copy (BR-06).
 */
export function MessageComposerDialog({ teamId, teamName, roster, draft, isSending, error, onSend, onClose }: MessageComposerDialogProps) {
  const { register, handleSubmit, control, formState, setValue } = useForm<MessageFormInput, unknown, MessageForm>({
    resolver: zodResolver(messageSchema),
    defaultValues: {
      subject: draft?.subject ?? '',
      body: draft?.body ?? '',
      channels: ['InApp', 'Sms'],
      audience: draft?.playerIds ? 'selected' : 'team',
      playerIds: draft?.playerIds ?? [],
    },
  })
  const audience = useWatch({ control, name: 'audience' })
  const channels = useWatch({ control, name: 'channels' })
  const body = useWatch({ control, name: 'body' })
  const noConsent = roster.filter((p) => !p.consentMessaging).length
  const usesPhone = channels.includes('Sms') || channels.includes('WhatsApp')

  // AI drafting: the coach describes the point, the assistant writes it out, and the text lands in the normal fields for editing.
  const [intent, setIntent] = useState('')
  const [tone, setTone] = useState<MessageTone>('Friendly')
  const [isAiAssisted, setAiAssisted] = useState(false)
  const draftMessage = useDraftMessage()
  const requestDraft = () =>
    draftMessage.mutate(
      { teamId, intent: intent.trim(), tone },
      {
        onSuccess: (result) => {
          setValue('subject', result.subject ?? '', { shouldValidate: true })
          setValue('body', result.body, { shouldValidate: true, shouldDirty: true })
          setAiAssisted(true)
        },
      },
    )

  const submit = (values: MessageForm) =>
    onSend({
      teamId,
      playerIds: values.audience === 'selected' ? values.playerIds : null,
      subject: values.subject || null,
      body: values.body,
      channels: values.channels,
      isAiAssisted,
    })

  return (
    <Modal title={t('הודעה ל{team}', { team: teamName })} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <FormAlert error={error} />
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">{t('נמענים')}</legend>
          <div className="flex gap-4 text-sm">
            <label className="flex items-center gap-2">
              <input type="radio" value="team" className="size-5 accent-brand-600" {...register('audience')} />
              {t('כל הקבוצה ({count})', { count: roster.length })}
            </label>
            <label className="flex items-center gap-2">
              <input type="radio" value="selected" className="size-5 accent-brand-600" {...register('audience')} />
              {t('שחקנים נבחרים')}
            </label>
          </div>
          {audience === 'selected' ? (
            <div className="max-h-40 space-y-1 overflow-y-auto rounded-xl bg-slate-50 p-3">
              {roster.map((player) => (
                <label key={player.playerId} className="flex items-center gap-2 text-sm">
                  <input type="checkbox" value={player.playerId} className="size-5 accent-brand-600" {...register('playerIds')} />
                  {player.fullName}
                </label>
              ))}
            </div>
          ) : null}
          {formState.errors.playerIds ? <p className="text-sm text-red-700">{formState.errors.playerIds.message}</p> : null}
        </fieldset>
        <fieldset className="space-y-2">
          <legend className="text-sm font-medium">{t('ערוצים')}</legend>
          <div className="grid grid-cols-2 gap-2 text-sm">
            {CHANNELS.map((channel) => (
              <label key={channel} className="flex items-center gap-2">
                <input type="checkbox" value={channel} className="size-5 accent-brand-600" {...register('channels')} />
                {CHANNEL_LABELS[channel]}
              </label>
            ))}
          </div>
          {formState.errors.channels ? <p className="text-sm text-red-700">{formState.errors.channels.message}</p> : null}
          {usesPhone && noConsent > 0 ? (
            <p className="text-xs text-amber-800">{t('{count} שחקנים בלי הסכמה ל-SMS/WhatsApp יקבלו רק את ההודעה באפליקציה.', { count: noConsent })}</p>
          ) : null}
          <p className="text-xs text-slate-500">
            {t('בגרסת הדמו SMS, WhatsApp ואימייל עוברים דרך ספק מדומה: הסטטוסים אמיתיים, אבל לא נשלחת הודעה לטלפון.')}
          </p>
        </fieldset>
        <details className="group rounded-xl bg-slate-50 p-3 ring-1 ring-slate-200">
          <summary className="cursor-pointer text-sm font-semibold text-brand-700">{t('נסח עם AI')}</summary>
          <div className="mt-3 space-y-2">
            <label htmlFor="ai-intent" className="block text-sm font-medium">
              {t('מה רוצים להגיד?')}
            </label>
            <input
              id="ai-intent"
              value={intent}
              maxLength={500}
              onChange={(e) => setIntent(e.target.value)}
              placeholder={t('למשל: האימון ביום חמישי עובר ל-21:00')}
              className="block min-h-11 w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-base shadow-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100"
            />
            <div className="flex flex-wrap items-center gap-3">
              <fieldset className="flex gap-3 text-sm">
                <legend className="sr-only">{t('טון')}</legend>
                {(['Friendly', 'Formal'] as const).map((value) => (
                  <label key={value} className="flex items-center gap-1.5">
                    <input
                      type="radio"
                      name="ai-tone"
                      checked={tone === value}
                      onChange={() => setTone(value)}
                      className="size-5 accent-brand-600"
                    />
                    {value === 'Friendly' ? t('חברי') : t('רשמי')}
                  </label>
                ))}
              </fieldset>
              <Button
                variant="secondary"
                className="min-h-9 px-3 py-1 text-sm"
                isLoading={draftMessage.isPending}
                disabled={intent.trim().length < 3}
                onClick={requestDraft}
              >
                {t('נסח')}
              </Button>
            </div>
            {draftMessage.isError ? (
              <p role="alert" className="text-xs text-amber-900">
                {describeAiError(draftMessage.error)}
              </p>
            ) : null}
            {isAiAssisted ? <p className="text-xs text-slate-500">{t('הטיוטה נכנסה לשדות למטה. כדאי לקרוא ולערוך לפני השליחה.')}</p> : null}
          </div>
        </details>
        <FormField label={t('נושא (לא חובה)')} error={formState.errors.subject?.message} {...register('subject')} />
        <div className="space-y-1">
          <label htmlFor="message-body" className="block text-sm font-medium">
            {t('הודעה')}
          </label>
          <textarea
            id="message-body"
            rows={4}
            maxLength={1000}
            aria-invalid={formState.errors.body ? true : undefined}
            className="block w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-base shadow-sm outline-none focus:border-brand-500 focus:ring-2 focus:ring-brand-100 aria-invalid:border-red-500"
            {...register('body')}
          />
          <p className="flex justify-between text-xs text-slate-500">
            <span className="text-red-700">{formState.errors.body?.message}</span>
            <span className="tabular-nums">{body.length}/1000</span>
          </p>
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSending}>
            {t('שליחה')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
