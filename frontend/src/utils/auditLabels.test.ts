import { describe, expect, it } from 'vitest'
import { en } from '../i18n/en'
import { AUDIT_ACTION_LABELS } from './auditLabels'

// `AUDIT_ACTION_LABELS` is built once at import time from `t()` (Hebrew is always the source at import time in tests,
// see I18nProvider), so the English side is checked directly against `en.ts` instead of re-importing under `applyLang('en')`.

describe('AUDIT_ACTION_LABELS', () => {
  it('has a Hebrew label for connecting and for disconnecting a player card (story A4 audit entries)', () => {
    expect(AUDIT_ACTION_LABELS['user.player.connected']).toBe('חיבור לכרטיס שחקן')
    expect(AUDIT_ACTION_LABELS['user.player.disconnected']).toBe('ניתוק מכרטיס שחקן')
  })

  it('has an English translation for both', () => {
    expect(en['חיבור לכרטיס שחקן']).toBeTruthy()
    expect(en['ניתוק מכרטיס שחקן']).toBeTruthy()
  })
})
