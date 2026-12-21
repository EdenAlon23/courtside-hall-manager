import { z } from 'zod'
import { t } from '../i18n'

/** Same rules as the server's FluentValidation validators; the server stays the source of truth. */
const israeliPhone = /^(?:\+?972|0)(?:[23489]\d{7}|5\d{8}|7\d{8})$/

export const loginSchema = z.object({
  email: z.email(t('כתובת מייל לא תקינה')),
  password: z.string().min(1, t('נא להזין סיסמה')),
})

const fullName = z.string().trim().min(2, t('נא להזין שם מלא')).max(100)
const optionalPhone = z
  .string()
  .trim()
  .refine((v) => v === '' || israeliPhone.test(v.replace(/[\s-]/g, '')), t('מספר טלפון ישראלי לא תקין'))
const newPassword = z.string().min(10, t('לפחות 10 תווים')).max(128)

export const registerSchema = z.object({
  fullName,
  email: z.email(t('כתובת מייל לא תקינה')).max(254),
  phone: optionalPhone.optional(),
  password: newPassword,
  acceptedPrivacyPolicy: z.boolean().refine((v) => v, t('יש לאשר שקראת את הודעת הפרטיות')),
})

export const deleteAccountSchema = z.object({
  password: z.string().min(1, t('נא להזין סיסמה')),
  confirm: z.boolean().refine((v) => v, t('יש לסמן שהבנת שהמחיקה סופית')),
})

export type DeleteAccountForm = z.infer<typeof deleteAccountSchema>

export type LoginForm = z.infer<typeof loginSchema>
export type RegisterForm = z.infer<typeof registerSchema>

export const profileSchema = z.object({ fullName, phone: optionalPhone })

export const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, t('נא להזין את הסיסמה הנוכחית')),
    newPassword,
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: t('הסיסמאות לא תואמות') })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ['newPassword'], message: t('הסיסמה החדשה חייבת להיות שונה מהנוכחית') })

export type ProfileForm = z.infer<typeof profileSchema>
export type ChangePasswordForm = z.infer<typeof changePasswordSchema>
