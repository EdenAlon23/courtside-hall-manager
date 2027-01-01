import { useState } from 'react'
import type { Availability, CourtAvailability, IsoDate } from '../models/booking'
import { canPressSlot, isSelectionFree, isSlotSelected, pressSlot, type SlotSelection } from '../utils/slotSelection'

interface SelectionState {
  date: IsoDate
  selection: SlotSelection | null
  /** The selected hours were taken by someone else (or passed) while they were on the screen. */
  wasLost: boolean
}

/**
 * The hours marked on one day. Another day, or new availability in which they are taken, clears them.
 * `isSaving`: while a booking is on its way its own hours turn "taken"; that is not a loss.
 */
export function useSlotSelection(date: IsoDate, availability: Availability | undefined, isSaving = false) {
  const [state, setState] = useState<SelectionState>({ date, selection: null, wasLost: false })
  const { selection, wasLost } = state
  const minMinutes = availability?.minBookingMinutes ?? 60

  // Adjusted during render, so hours that are gone are never shown as selected.
  if (state.date !== date) setState({ date, selection: null, wasLost: false })
  else if (selection && availability && !isSaving) {
    const court = availability.courts.find((c) => c.courtId === selection.courtId)
    if (!isSelectionFree(court, selection)) setState({ date, selection: null, wasLost: true })
  }

  return {
    selection,
    wasLost,
    press: (court: CourtAvailability, time: string) =>
      setState((previous) => ({ date, selection: pressSlot(court, previous.selection, time, minMinutes), wasLost: false })),
    canPress: (court: CourtAvailability, time: string) => canPressSlot(court, selection, time, minMinutes),
    isSelected: (court: CourtAvailability, time: string) => isSlotSelected(selection, court.courtId, time),
    clear: () => setState({ date, selection: null, wasLost: false }),
  }
}

export type SlotPicker = ReturnType<typeof useSlotSelection>
