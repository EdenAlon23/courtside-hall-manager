import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { applyLang } from '../i18n'
import type { WeekAvailability } from '../models/booking'
import { startOfWeek, todayInHall, weekDates } from '../utils/hallTime'
import { WeekAvailabilityTable } from './WeekAvailabilityTable'

const HEBREW = /[֐-׿]/

function week(courtName: string): WeekAvailability {
  const hours = (statuses: WeekAvailability['days'][number]['hours'][number]['status'][]) =>
    statuses.map((status, i) => ({ hour: 7 + i, status }))
  return {
    start: '2027-01-03',
    courtId: 'c1',
    courtName,
    allowsHalfBooking: true,
    days: [
      { date: '2027-01-03', hours: hours(['Free', 'Partial', 'Taken']) },
      { date: '2027-01-04', hours: hours(['Unavailable', 'Free', 'Taken']) },
      { date: '2027-01-05', hours: hours(['Free', 'Free', 'Free']) },
      { date: '2027-01-06', hours: hours(['Free', 'Free', 'Free']) },
      { date: '2027-01-07', hours: hours(['Free', 'Free', 'Free']) },
      { date: '2027-01-08', hours: hours(['Free', 'Free', 'Free']) },
      { date: '2027-01-09', hours: hours(['Free', 'Free', 'Free']) },
    ],
  }
}

describe('WeekAvailabilityTable', () => {
  it('is a real table with weekdays and hours as headers', () => {
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={vi.fn()} />)
    expect(screen.getByRole('table')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'שעה' })).toBeInTheDocument()
    expect(screen.getByRole('rowheader', { name: '07:00' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /ראשון/ })).toBeInTheDocument()
  })

  it('marks every status by text as well as color (not by color alone)', () => {
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={vi.fn()} />)
    const sundayRow = screen.getByRole('rowheader', { name: '07:00' }).closest('tr') as HTMLElement
    // Several days share "Free" at 07:00, so scope to Sunday's own cell (the first column after the row header).
    const [sundayCell] = within(sundayRow).getAllByRole('cell') as [HTMLElement]
    expect(within(sundayCell).getByText('פנוי')).toBeInTheDocument() // Free, Sunday 07:00
    const secondRow = screen.getByRole('rowheader', { name: '08:00' }).closest('tr') as HTMLElement
    expect(within(secondRow).getByText('חלקי')).toBeInTheDocument() // Partial
    const thirdRow = screen.getByRole('rowheader', { name: '09:00' }).closest('tr') as HTMLElement
    expect(within(thirdRow).getAllByText('תפוס').length).toBeGreaterThan(0) // Taken
    expect(within(sundayRow).getByText('עבר / סגור')).toBeInTheDocument() // Monday's Unavailable 07:00 shown in the 07:00 row... see below
  })

  it('opens the day view when a free or partial cell is clicked, but not a taken one', async () => {
    const onOpenDay = vi.fn()
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={onOpenDay} />)
    const sundayRow = screen.getByRole('rowheader', { name: '07:00' }).closest('tr') as HTMLElement
    const [sundayCell] = within(sundayRow).getAllByRole('cell') as [HTMLElement]

    await userEvent.click(within(sundayCell).getByRole('button', { name: 'פנוי' }))
    expect(onOpenDay).toHaveBeenCalledWith('2027-01-03')

    const takenRow = screen.getByRole('rowheader', { name: '09:00' }).closest('tr') as HTMLElement
    expect(within(takenRow).queryByRole('button', { name: 'תפוס' })).not.toBeInTheDocument()
  })

  it('opens the day view from a weekday header', async () => {
    const onOpenDay = vi.fn()
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={onOpenDay} />)
    await userEvent.click(screen.getByRole('button', { name: /ראשון/ }))
    expect(onOpenDay).toHaveBeenCalledWith('2027-01-03')
  })

  it('lists all four statuses in a legend', () => {
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={vi.fn()} />)
    const legend = screen.getByRole('list', { name: 'מקרא' })
    expect(within(legend).getByText('פנוי')).toBeInTheDocument()
    expect(within(legend).getByText('חלקי')).toBeInTheDocument()
    expect(within(legend).getByText('תפוס')).toBeInTheDocument()
    expect(within(legend).getByText('עבר / סגור')).toBeInTheDocument()
  })

  it('does not scroll when the shown week does not include today', () => {
    const scrollSpy = vi.spyOn(HTMLElement.prototype, 'scrollIntoView').mockImplementation(() => {})
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={vi.fn()} />)
    expect(scrollSpy).not.toHaveBeenCalled()
    scrollSpy.mockRestore()
  })

  it("scrolls the table container to today's column when the shown week includes today", () => {
    const scrollSpy = vi.spyOn(HTMLElement.prototype, 'scrollIntoView').mockImplementation(() => {})
    const today = todayInHall()
    const start = startOfWeek(today)
    const thisWeek: WeekAvailability = {
      start,
      courtId: 'c1',
      courtName: 'מגרש 1',
      allowsHalfBooking: true,
      days: weekDates(start).map((date) => ({ date, hours: [{ hour: 8, status: 'Free' }] })),
    }
    render(<WeekAvailabilityTable week={thisWeek} onOpenDay={vi.fn()} />)

    expect(scrollSpy).toHaveBeenCalled()
    scrollSpy.mockRestore()
  })
})

describe('language', () => {
  afterEach(() => applyLang('he'))

  it('shows only Hebrew chrome in Hebrew mode', () => {
    render(<WeekAvailabilityTable week={week('מגרש 1')} onOpenDay={vi.fn()} />)
    expect(screen.getByText('שעה')).toBeInTheDocument()
    expect(screen.getByRole('list', { name: 'מקרא' })).toBeInTheDocument()
    expect(screen.queryByText('Free')).not.toBeInTheDocument()
  })

  it('shows only English chrome in English mode, with no leaked Hebrew', () => {
    applyLang('en')
    render(<WeekAvailabilityTable week={week('Court 1')} onOpenDay={vi.fn()} />)

    // "שעה" is shared with other screens' time-field labels, so it is "Time" in English (not "Hour").
    expect(screen.getByText('Time')).toBeInTheDocument()
    expect(screen.getByRole('list', { name: 'Legend' })).toBeInTheDocument()
    // Each status text appears both in the legend and in one or more cells, so there may be several matches.
    expect(screen.getAllByText('Free').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Partial').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Taken').length).toBeGreaterThan(0)
    expect(screen.getAllByText('Past / closed').length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: /Sunday/ })).toBeInTheDocument()
    expect(HEBREW.test(document.body.textContent ?? '')).toBe(false)
  })
})
