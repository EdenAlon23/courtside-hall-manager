import { z } from 'zod'

/** Same rules as the server's FluentValidation validators; the server stays the source of truth. */
const israeliPhone = /^(?:\+?972|0)(?:[23489]\d{7}|5\d{8}|7\d{8})$/

export const loginSchema = z.object({
  email: z.email('כתובת מייל לא תקינה'),
  password: z.string().min(1, 'נא להזין סיסמה'),
})

const fullName = z.string().trim().min(2, 'נא להזין שם מלא').max(100)
const optionalPhone = z
  .string()
  .trim()
  .refine((v) => v === '' || israeliPhone.test(v.replace(/[\s-]/g, '')), 'מספר טלפון ישראלי לא תקין')
const newPassword = z.string().min(10, 'לפחות 10 תווים').max(128)

export const registerSchema = z.object({
  fullName,
  email: z.email('כתובת מייל לא תקינה').max(254),
  phone: optionalPhone.optional(),
  password: newPassword,
})

export type LoginForm = z.infer<typeof loginSchema>
export type RegisterForm = z.infer<typeof registerSchema>

export const profileSchema = z.object({ fullName, phone: optionalPhone })

export const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'נא להזין את הסיסמה הנוכחית'),
    newPassword,
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'הסיסמאות לא תואמות' })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ['newPassword'], message: 'הסיסמה החדשה חייבת להיות שונה מהנוכחית' })

export type ProfileForm = z.infer<typeof profileSchema>
export type ChangePasswordForm = z.infer<typeof changePasswordSchema>
