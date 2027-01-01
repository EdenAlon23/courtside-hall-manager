import { afterEach, describe, expect, it } from 'vitest'
import { en } from './en'
import { applyLang, getLang, intlLocale, t } from './index'

// Every source file as text (Vite resolves the glob at build time, so this needs no Node APIs).
const sources = import.meta.glob(['../**/*.ts', '../**/*.tsx', '!../**/*.test.ts', '!../**/*.test.tsx', '!../i18n/**', '!../test/**'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>
// The rest of i18n/ holds translations, not UI text.
Object.assign(sources, import.meta.glob('./index.ts', { query: '?raw', import: 'default', eager: true }))

/** Labeled in their own language on purpose (see LanguageToggle). */
const ALLOWED_UNTRANSLATED = new Set(['../components/LanguageToggle.tsx'])

const HEBREW = /[֐-׿]/
const T_CALL = /\bt\((['"])((?:(?!\1).)*)\1/g
const stripComments = (code: string) => code.replace(/\/\*[\s\S]*?\*\//g, '').replace(/^\s*\/\/.*$/gm, '').replace(/\{\/\*[\s\S]*?\*\/\}/g, '')
const placeholders = (text: string) => [...text.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort()

describe('English translations', () => {
  it('scans the real source tree', () => {
    expect(Object.keys(sources).length).toBeGreaterThan(40)
  })

  it('has an English entry for every t() string, with the same placeholders', () => {
    const missing: string[] = []
    const mismatched: string[] = []
    for (const [file, code] of Object.entries(sources)) {
      for (const [, , source] of code.matchAll(T_CALL)) {
        if (!source || !HEBREW.test(source)) continue
        const english = en[source]
        if (english === undefined) missing.push(`${file}: ${source}`)
        else if (placeholders(english).join() !== placeholders(source).join()) mismatched.push(source)
      }
    }
    expect(missing).toEqual([])
    expect(mismatched).toEqual([])
  })

  it('leaves no Hebrew text outside t()', () => {
    const leaks: string[] = []
    for (const [file, code] of Object.entries(sources)) {
      if (ALLOWED_UNTRANSLATED.has(file)) continue
      stripComments(code)
        .split('\n')
        .forEach((line, i) => {
          if (HEBREW.test(line.replace(T_CALL, ''))) leaks.push(`${file}:${i + 1}: ${line.trim()}`)
        })
    }
    expect(leaks).toEqual([])
  })

  it('has no English entry left without a Hebrew source in the code', () => {
    const used = new Set<string>()
    for (const code of Object.values(sources)) for (const [, , source] of code.matchAll(T_CALL)) if (source) used.add(source)
    expect(Object.keys(en).filter((key) => !used.has(key))).toEqual([])
  })
})

describe('t()', () => {
  afterEach(() => applyLang('he'))

  it('returns Hebrew by default and fills placeholders', () => {
    applyLang('he')
    expect(t('עד {time}', { time: '20:00' })).toBe('עד 20:00')
    expect(intlLocale()).toBe('he-IL')
  })

  it('translates to English and switches the document direction', () => {
    applyLang('en')
    expect(getLang()).toBe('en')
    expect(t('עד {time}', { time: '20:00' })).toBe('until 20:00')
    expect(document.documentElement.dir).toBe('ltr')
    expect(intlLocale()).toBe('en-GB')
  })

  it('translates the page description', () => {
    const meta = document.createElement('meta')
    meta.name = 'description'
    document.head.append(meta)
    applyLang('en')
    expect(meta.content).toMatch(/^Courtside: basketball hall/)
    applyLang('he')
    expect(meta.content).toContain('ניהול אולם כדורסל')
    meta.remove()
  })

  it('falls back to the source text for an unknown string, never a blank', () => {
    applyLang('en')
    expect(t('מחרוזת שלא קיימת')).toBe('מחרוזת שלא קיימת')
  })
})
