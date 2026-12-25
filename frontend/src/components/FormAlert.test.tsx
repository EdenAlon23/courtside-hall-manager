import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { ApiError } from '../services/apiClient'
import { FormAlert } from './FormAlert'

describe('FormAlert', () => {
  it.each([new ApiError(404, 'Not Found'), new ApiError(405, 'Method Not Allowed')])(
    'says "coming soon" when the server does not have the endpoint yet (%s)',
    (error) => {
      render(<FormAlert error={error} />)
      expect(screen.getByRole('status')).toHaveTextContent('בקרוב')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    },
  )

  it('shows the server\'s own reason for a conflict', () => {
    const title = 'זה מנהל האולם הפעיל היחיד. יש למנות מנהל נוסף קודם.'
    render(<FormAlert error={new ApiError(409, title, undefined, {}, { title })} />)
    expect(screen.getByRole('alert')).toHaveTextContent(title)
  })

  it('still shows an error for a missing record', () => {
    render(<FormAlert error={new ApiError(404, "Team '1' was not found.")} />)
    expect(screen.getByRole('alert')).toHaveTextContent('משהו השתבש')
  })
})
