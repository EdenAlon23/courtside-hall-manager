const formatter = new Intl.NumberFormat('he-IL', { style: 'currency', currency: 'ILS', maximumFractionDigits: 0 })

export const formatShekels = (amount: number): string => formatter.format(amount)
