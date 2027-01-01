import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import type { PaymentMethod, RecordPaymentRequest } from '../models/booking'
import { paymentSchema, type PaymentForm, type PaymentFormInput } from '../schemas/bookingSchemas'
import { PAYMENT_METHOD_LABELS } from '../utils/bookingLabels'
import { formatShekels } from '../utils/currency'
import { refusalMessage } from '../utils/apiErrors'
import { Button } from './Button'
import { FormAlert } from './FormAlert'
import { FormField } from './FormField'
import { Modal } from './Modal'
import { SelectField } from './SelectField'
import { t } from '../i18n'

interface PaymentDialogProps {
  title: string
  outstanding: number
  isSaving: boolean
  error: unknown
  onSubmit: (request: RecordPaymentRequest) => void
  onClose: () => void
}

const METHODS = Object.entries(PAYMENT_METHOD_LABELS).map(([value, label]) => ({ value, label }))

export function PaymentDialog({ title, outstanding, isSaving, error, onSubmit, onClose }: PaymentDialogProps) {
  const { register, handleSubmit, formState } = useForm<PaymentFormInput, unknown, PaymentForm>({
    resolver: zodResolver(paymentSchema),
    defaultValues: { amount: outstanding, method: 'Bit', reference: '' },
  })

  const submit = (values: PaymentForm) =>
    onSubmit({ amount: values.amount, method: values.method as PaymentMethod, reference: values.reference.trim() || null })

  return (
    <Modal title={title} onClose={onClose}>
      <form noValidate onSubmit={(e) => void handleSubmit(submit)(e)} className="space-y-4">
        <p className="text-sm text-slate-600">{t('יתרה לתשלום: {amount}', { amount: formatShekels(outstanding) })}</p>
        <FormAlert error={error} message={refusalMessage(error)} />
        <FormField
          label={t('סכום (₪)')}
          type="number"
          inputMode="decimal"
          step="0.01"
          min={0.01}
          max={outstanding}
          error={formState.errors.amount?.message}
          {...register('amount')}
        />
        <SelectField label={t('אמצעי תשלום')} options={METHODS} {...register('method')} />
        <FormField label={t('אסמכתא (לא חובה)')} maxLength={100} error={formState.errors.reference?.message} {...register('reference')} />
        <div className="flex justify-end gap-2 pt-2">
          <Button variant="ghost" onClick={onClose}>
            {t('ביטול')}
          </Button>
          <Button type="submit" isLoading={isSaving}>
            {t('רישום תשלום')}
          </Button>
        </div>
      </form>
    </Modal>
  )
}
