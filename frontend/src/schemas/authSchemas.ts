import { z } from 'zod'

/** Same rules as the server's FluentValidation validators; the server stays the source of truth. */
const israeliPhone = /^(?:\+?972|0)(?:[23489]\d{7}|5\d{8}|7\d{8})$/

export const loginSchema = z.object({
  email: z.email('כתובת מייל לא תקינה'),
  password: z.string().min(1, 'נא להזין סיסמה'),
})

export const registerSchema = z.object({
  fullName: z.string().trim().min(2, 'נא להזין שם מלא').max(100),
  email: z.email('כתובת מייל לא תקינה').max(254),
  phone: z
    .string()
    .trim()
    .refine((v) => v === '' || israeliPhone.test(v.replace(/[\s-]/g, '')), 'מספר טלפון ישראלי לא תקין')
    .optional(),
  password: z.string().min(10, 'לפחות 10 תווים').max(128),
})

export type LoginForm = z.infer<typeof loginSchema>
export type RegisterForm = z.infer<typeof registerSchema>
