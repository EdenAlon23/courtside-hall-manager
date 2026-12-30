import { fireEvent, render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { addDays, todayInHall } from '../utils/hallTime'
import { DayNavigator } from './DayNavigator'

const today = todayInHall()

function renderNavigator(date: string) {
  const onChange = vi.fn()
  render(<DayNavigator date={date} onChange={onChange} />)
  return { onChange, strip: within(screen.getByRole('list', { name: 'בחירת יום' })) }
}

describe('DayNavigator', () => {
  it('offers 14 days from today, marks today in words and the selected day for screen readers', async () => {
    const { onChange, strip } = renderNavigator(addDays(today, 2))
    const days = strip.getAllByRole('button')
    expect(days).toHaveLength(14)
    expect(days[0]).toHaveTextContent('היום')
    expect(days[0]).not.toHaveAttribute('aria-current')
    expect(days[2]).toHaveAttribute('aria-current', 'date')

    await userEvent.click(days[5]!)
    expect(onChange).toHaveBeenCalledWith(addDays(today, 5))
  })

  it('offers a way back to today when the strip shows other weeks', async () => {
    const { onChange, strip } = renderNavigator(addDays(today, 60))
    expect(strip.queryByText('היום')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'היום' }))
    expect(onChange).toHaveBeenCalledWith(today)
  })

  it('moves focus to the selected day when the "today" button disappears', async () => {
    function Page() {
      const [date, setDate] = useState(addDays(today, 60))
      return <DayNavigator date={date} onChange={setDate} />
    }
    render(<Page />)
    await userEvent.click(screen.getByRole('button', { name: 'היום' }))
    expect(screen.getByRole('button', { current: 'date' })).toHaveFocus()
    expect(screen.getByRole('button', { current: 'date' })).toHaveTextContent('היום')
  })

  it('goes to the date picked, and ignores a cleared field', async () => {
    const { onChange } = renderNavigator(today)
    await userEvent.click(screen.getByRole('button', { name: 'בחירת תאריך' }))
    const field = screen.getByLabelText('בחירת תאריך')

    fireEvent.change(field, { target: { value: '' } })
    expect(onChange).not.toHaveBeenCalled()
    fireEvent.change(field, { target: { value: '2027-03-04' } })
    expect(onChange).toHaveBeenCalledExactlyOnceWith('2027-03-04')
  })

  it('lets a year be typed digit by digit, and goes back to the shown day when it is left unfinished', async () => {
    const { onChange } = renderNavigator(today)
    await userEvent.click(screen.getByRole('button', { name: 'בחירת תאריך' }))
    const field = screen.getByLabelText('בחירת תאריך')

    fireEvent.change(field, { target: { value: '0002-03-04' } })
    expect(field).toHaveValue('0002-03-04')
    expect(onChange).not.toHaveBeenCalled()
    fireEvent.blur(field)
    expect(field).toHaveValue(today)
  })

  it('shows the date field itself when the browser cannot open its picker from a button', async () => {
    renderNavigator(today)
    await userEvent.click(screen.getByRole('button', { name: 'בחירת תאריך' }))
    expect(screen.getByLabelText('בחירת תאריך')).toHaveFocus()
    expect(screen.queryByRole('button', { name: 'בחירת תאריך' })).not.toBeInTheDocument()
  })
})
