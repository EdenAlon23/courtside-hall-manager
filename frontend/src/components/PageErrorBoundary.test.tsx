import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Link, MemoryRouter, Route, Routes } from 'react-router'
import { PageErrorBoundary } from './PageErrorBoundary'

function Broken(): never {
  throw new Error('boom')
}

describe('PageErrorBoundary', () => {
  it('keeps the navigation when a page throws, and recovers on the next page', async () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined)
    render(
      <MemoryRouter initialEntries={['/broken']}>
        <nav>
          <Link to="/fine">next</Link>
        </nav>
        <PageErrorBoundary>
          <Routes>
            <Route path="/broken" element={<Broken />} />
            <Route path="/fine" element={<p>fine page</p>} />
          </Routes>
        </PageErrorBoundary>
      </MemoryRouter>,
    )
    expect(screen.getByRole('alert')).toHaveTextContent('משהו השתבש בדף הזה')

    await userEvent.click(screen.getByRole('link', { name: 'next' }))
    expect(screen.getByText('fine page')).toBeInTheDocument()
    consoleError.mockRestore()
  })
})
