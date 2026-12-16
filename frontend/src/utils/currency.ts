import { intlLocale } from '../i18n'
const formatter = new Intl.NumberFormat(intlLocale(), { style: 'currency', currency: 'ILS', maximumFractionDigits: 0 })

export const formatShekels = (amount: number): string => formatter.format(amount)
