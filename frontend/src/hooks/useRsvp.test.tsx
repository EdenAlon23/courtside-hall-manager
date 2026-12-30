import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { act, renderHook, waitFor } from '@testing-library/react'
import type { ReactNode } from 'react'
import type { RsvpStatus, TeamEvent } from '../models/team'
import { ApiError } from '../services/apiClient'
import { eventService } from '../services/teamService'
import { makeEvent } from '../test/fixtures'
import { useRsvp } from './useRsvp'

vi.mock('../services/teamService', () => ({ eventService: { rsvp: vi.fn() } }))
const rsvp = vi.mocked(eventService.rsvp)

const KEY = ['events', 'mine', 'range']
const event = makeEvent()

interface Reply {
  accept: () => void
  refuse: () => void
}

/** Every answer waits until the test accepts or refuses it. */
function setup() {
  const replies: Reply[] = []
  rsvp.mockImplementation(
    () =>
      new Promise((resolve, reject) => {
        replies.push({ accept: () => resolve(event), refuse: () => reject(new ApiError(409, 'changed')) })
      }),
  )
  const client = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
  client.setQueryData(KEY, [event])
  const invalidate = vi.spyOn(client, 'invalidateQueries')
  const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>
  const { result } = renderHook(() => useRsvp(), { wrapper })
  const shown = () => client.getQueryData<TeamEvent[]>(KEY)?.[0]?.myRsvp
  const answer = async (status: RsvpStatus) => {
    act(() => result.current.mutate({ event, status }))
    await waitFor(() => expect(shown()).toBe(status))
  }
  const reply = async (index: number, how: keyof Reply) => {
    await waitFor(() => expect(replies.length).toBeGreaterThan(index))
    await act(async () => replies[index]?.[how]())
  }
  const settled = () => waitFor(() => expect(client.isMutating()).toBe(0))
  return { answer, reply, settled, shown, invalidate }
}

describe('useRsvp', () => {
  afterEach(() => vi.resetAllMocks())

  it('sends the start time the player saw', async () => {
    const { answer, reply } = setup()
    await answer('Going')
    await reply(0, 'accept')
    expect(rsvp).toHaveBeenCalledExactlyOnceWith('e1', 'Going', event.startUtc)
  })

  it('keeps the newer answer when an older one fails, and refetches only after the last', async () => {
    const { answer, reply, settled, shown, invalidate } = setup()
    await answer('Going')
    await answer('Maybe')

    await reply(0, 'refuse')
    await waitFor(() => expect(rsvp).toHaveBeenCalledTimes(2))
    expect(shown()).toBe('Maybe')
    expect(invalidate).not.toHaveBeenCalled()

    await reply(1, 'accept')
    await settled()
    expect(shown()).toBe('Maybe')
    expect(invalidate).toHaveBeenCalledWith({ queryKey: ['events'] })
  })

  it('ends on the original answer when two answers fail, not on the first refused one', async () => {
    const { answer, reply, settled, shown } = setup()
    await answer('Going')
    await answer('Maybe')
    await reply(0, 'refuse')
    await reply(1, 'refuse')
    await settled()
    expect(shown()).toBeNull()
  })

  it('ends on the accepted answer when only the newer one fails', async () => {
    const { answer, reply, settled, shown } = setup()
    await answer('Going')
    await answer('Maybe')
    await reply(0, 'accept')
    await reply(1, 'refuse')
    await settled()
    expect(shown()).toBe('Going')
  })
})
