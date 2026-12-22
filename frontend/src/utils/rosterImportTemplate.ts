import { t } from '../i18n'

/**
 * Header row (the exact column names the server recognizes, see the roster-import contract) plus one made-up
 * example row, in the current UI language. Read when the dialog downloads the template.
 */
export function rosterTemplateRows(): string[][] {
  const header = [t('שם מלא'), t('טלפון'), t('מספר חולצה'), t('אימייל'), t('תאריך לידה'), t('שם הורה'), t('טלפון הורה')]
  const example = [t('נועה כהן'), '0501234567', '7', 'noa@example.com', '01/03/2012', t('דנה כהן'), '0521234567']
  return [header, example]
}
