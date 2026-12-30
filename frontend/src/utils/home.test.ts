import { describe, expect, it } from 'vitest'
import { greetingName } from './home'

describe('greetingName', () => {
  it('uses the first name', () => {
    expect(greetingName('  נועה בן דוד ')).toBe('נועה')
  })

  it('shows a tagged demo title whole, without the tag', () => {
    expect(greetingName('מנהל האולם (דמו)')).toBe('מנהל האולם')
    expect(greetingName('Hall Manager (demo)')).toBe('Hall Manager')
  })
})
