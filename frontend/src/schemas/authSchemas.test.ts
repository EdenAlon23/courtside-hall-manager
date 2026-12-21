import { registerSchema } from './authSchemas'

describe('registerSchema', () => {
  const valid = { fullName: 'עומר', email: 'omer@example.com', password: 'Strong-Pass-2026', phone: '', acceptedPrivacyPolicy: true }

  it('requires accepting the privacy notice', () => {
    expect(registerSchema.safeParse({ ...valid, acceptedPrivacyPolicy: false }).success).toBe(false)
  })

  it('accepts a valid registration', () => {
    expect(registerSchema.safeParse(valid).success).toBe(true)
  })

  it.each(['050-123-4567', '+972501234567', '03-6123456'])('accepts Israeli phone %s', (phone) => {
    expect(registerSchema.safeParse({ ...valid, phone }).success).toBe(true)
  })

  it('rejects a short password', () => {
    expect(registerSchema.safeParse({ ...valid, password: 'short' }).success).toBe(false)
  })

  it('rejects an invalid phone', () => {
    expect(registerSchema.safeParse({ ...valid, phone: '12345' }).success).toBe(false)
  })
})
