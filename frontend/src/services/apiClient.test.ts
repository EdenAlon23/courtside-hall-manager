import { ApiError, shouldRetryQuery } from './apiClient'

describe('shouldRetryQuery', () => {
  it.each([400, 401, 403, 404, 405, 409])('does not repeat a final answer (%s)', (status) => {
    expect(shouldRetryQuery(0, new ApiError(status, 'no'))).toBe(false)
  })

  it.each([new ApiError(408, 'timeout'), new ApiError(429, 'slow down'), new ApiError(503, 'waking up'), new TypeError('network')])(
    'tries up to 3 more times when waiting can help (%s)',
    (error) => {
      expect(shouldRetryQuery(0, error)).toBe(true)
      expect(shouldRetryQuery(3, error)).toBe(false)
    },
  )
})
