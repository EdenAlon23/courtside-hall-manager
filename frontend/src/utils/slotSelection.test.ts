import type { AvailabilitySlot, CourtAvailability } from '../models/booking'
import { addMinutes } from './hallTime'
import { canPressSlot, firstFreeStart, fittingMinutes, isSelectionFree, isSlotSelected, pressSlot, type SlotSelection } from './slotSelection'

// `player-booking.md`, "Choosing hours".

const DATE = '2027-01-05'

/** Half-hour slots from `open`. One letter each: F free, A/B only that half is free, x taken. */
function court(pattern: string, { id = 'c1', open = '18:00' } = {}): CourtAvailability {
  const slots = [...pattern].map((mark, i): AvailabilitySlot => {
    const start = addMinutes(open, i * 30)
    return {
      startLocal: `${DATE}T${start}:00`,
      endLocal: `${DATE}T${addMinutes(start, 30)}:00`,
      isAvailable: mark === 'F',
      halfAAvailable: mark === 'F' || mark === 'A',
      halfBAvailable: mark === 'F' || mark === 'B',
    }
  })
  return { courtId: id, courtName: `מגרש ${id}`, allowsHalfBooking: true, slots }
}

/** Presses in order, with a one-hour minimum. */
const press = (c: CourtAvailability, ...times: string[]) =>
  times.reduce<SlotSelection | null>((selection, time) => pressSlot(c, selection, time, 60), null)

const brief = (s: SlotSelection | null) => s && `${s.courtId} ${s.startTime}+${s.minutes} ${s.area}`

describe('pressSlot', () => {
  it.each([
    ['selects the minimum length', 'FFFFFFFF', ['18:00'], 'c1 18:00+60 Full'],
    ['extends to include a later hour', 'FFFFFFFF', ['18:00', '20:30'], 'c1 18:00+180 Full'],
    ['ends the range at an hour inside it', 'FFFFFFFF', ['18:00', '20:30', '19:00'], 'c1 18:00+90 Full'],
    ['never gets shorter than the minimum', 'FFFFFFFF', ['18:00', '20:30', '18:30'], 'c1 18:00+60 Full'],
    ['starts again at an earlier hour', 'FFFFFFFF', ['20:00', '18:30'], 'c1 18:30+60 Full'],
    ['starts again across a taken slot', 'FFFxFFFF', ['18:00', '20:00'], 'c1 20:00+60 Full'],
    ['clears on the start', 'FFFFFFFF', ['18:00', '20:00', '18:00'], null],
    ['takes the half that is free', 'AAAxBBB', ['18:00'], 'c1 18:00+60 HalfA'],
    ['extends a half into hours when the whole court is free', 'AAFF', ['18:00', '19:30'], 'c1 18:00+120 HalfA'],
    ['does not turn a whole court into a half to reach further', 'FFAA', ['18:00', '19:30'], 'c1 18:00+60 Full'],
    ['does not join two different halves', 'AABB', ['18:00', '19:00'], 'c1 19:00+60 HalfB'],
    ['books a half where only the half lasts for the minimum', 'FAA', ['18:00'], 'c1 18:00+60 HalfA'],
    ['cannot start too close to a taken slot', 'FxFF', ['18:00'], null],
    ['cannot start too close to closing time', 'FFF', ['19:00'], null],
    ['can end a range at an hour that cannot start one', 'FFFx', ['18:00', '19:00'], 'c1 18:00+90 Full'],
    ['ignores a taken slot', 'FFxx', ['18:00', '19:00'], 'c1 18:00+60 Full'],
  ])('%s', (_name, pattern, times, expected) => {
    expect(brief(press(court(pattern), ...times))).toBe(expected)
  })

  it('takes at most 8 hours; further away a new selection starts', () => {
    const day = court('F'.repeat(30), { open: '08:00' })
    expect(brief(press(day, '08:00', '15:30'))).toBe('c1 08:00+480 Full')
    expect(brief(press(day, '08:00', '16:00'))).toBe('c1 16:00+60 Full')
  })

  it('starts again on another court', () => {
    const first = press(court('FFFF'), '18:00')
    expect(brief(pressSlot(court('FFFF', { id: 'c2' }), first, '19:00', 60))).toBe('c2 19:00+60 Full')
  })
})

describe('the state of an hour', () => {
  const day = court('FFFxFF')
  it('is pressable when it can start or end a range', () => {
    expect(canPressSlot(day, null, '18:00', 60)).toBe(true)
    expect(canPressSlot(day, null, '19:00', 60)).toBe(false)
    expect(canPressSlot(day, press(day, '18:00'), '19:00', 60)).toBe(true)
    expect(canPressSlot(day, press(day, '18:00'), '18:30', 60)).toBe(true)
  })

  it('is selected from the start up to the end, on its own court', () => {
    const selection = press(day, '18:00')
    expect(['18:00', '18:30', '19:00'].map((time) => isSlotSelected(selection, 'c1', time))).toEqual([true, true, false])
    expect(isSlotSelected(selection, 'c2', '18:00')).toBe(false)
  })

  it('is lost when part of it is taken, or the court is gone', () => {
    const selection = press(day, '18:00') as SlotSelection
    expect(isSelectionFree(day, selection)).toBe(true)
    expect(isSelectionFree(court('FAFF'), selection)).toBe(false)
    expect(isSelectionFree(undefined, selection)).toBe(false)
  })
})

describe('defaults', () => {
  it('takes two hours, or what fits before the next booking', () => {
    expect(fittingMinutes(court('FFFFFF'), '18:00', 'Full', 60)).toBe(120)
    expect(fittingMinutes(court('FFFxFF'), '18:00', 'Full', 60)).toBe(90)
  })

  it('finds the first time anywhere, and prefers the court on the screen at that time', () => {
    const busy = court('xxFF')
    const free = court('xFFF', { id: 'c2' })
    expect(firstFreeStart([busy, free], 60, 'c1')).toMatchObject({ time: '18:30', court: { courtId: 'c2' }, area: 'Full' })
    expect(firstFreeStart([court('FF'), court('FF', { id: 'c2' })], 60, 'c2')).toMatchObject({ time: '18:00', court: { courtId: 'c2' } })
    expect(firstFreeStart([court('AA'), court('FF', { id: 'c2' })], 60, null)).toMatchObject({ court: { courtId: 'c2' } })
    expect(firstFreeStart([court('xxFx')], 60, null)).toBeNull()
  })
})
