import { afterEach, describe, expect, it } from 'vitest'
import { applyLang } from '../i18n'
import { rosterTemplateRows } from './rosterImportTemplate'

describe('rosterTemplateRows', () => {
  afterEach(() => applyLang('he'))

  it('has the Hebrew column names the server recognizes, and one example row of the same length', () => {
    const [header, example] = rosterTemplateRows()
    expect(header).toEqual(['שם מלא', 'טלפון', 'מספר חולצה', 'אימייל', 'תאריך לידה', 'שם הורה', 'טלפון הורה'])
    expect(example).toHaveLength(header!.length)
  })

  it('switches to the English column names in English mode', () => {
    applyLang('en')
    const [header] = rosterTemplateRows()
    expect(header).toEqual(['Full name', 'Phone', 'Jersey number', 'Email', 'Birth date', 'Guardian name', 'Guardian phone'])
  })
})
