import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router'
import type { ImportResult } from '../models/rosterImport'
import { ApiError } from '../services/apiClient'
import { teamService } from '../services/teamService'
import { RosterImportDialog } from './RosterImportDialog'

vi.mock('../services/teamService', () => ({ teamService: { importRoster: vi.fn() } }))

const importRoster = vi.mocked(teamService.importRoster)

function renderDialog() {
  const onImported = vi.fn()
  const onClose = vi.fn()
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <RosterImportDialog teamId="t1" onImported={onImported} onClose={onClose} />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return { onImported, onClose }
}

function csvFile(name = 'roster.csv') {
  return new File(['שם מלא,טלפון\nדן לוי,0501234567'], name, { type: 'text/csv' })
}

const tickPrivacyBox = () => userEvent.click(screen.getByRole('checkbox', { name: /יודע שהפרטים שלו נשמרים/ }))

describe('RosterImportDialog', () => {
  afterEach(() => vi.clearAllMocks())

  it('shows a prompt before any file is chosen, with the import button disabled', () => {
    renderDialog()
    expect(screen.getByText('בחרו קובץ כדי להתחיל.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'ייבוא לקבוצה' })).toBeDisabled()
  })

  it('runs a dry run as soon as a file is chosen and shows the per-row results', async () => {
    const result: ImportResult = {
      dryRun: true,
      saved: false,
      totalRows: 2,
      validRows: 1,
      importedCount: 0,
      rows: [
        { line: 2, fullName: 'נועה כהן', phone: '+972501234567', jerseyNumber: 7, errors: [] },
        {
          line: 3,
          fullName: 'דן לוי',
          phone: '12',
          jerseyNumber: 7,
          errors: [{ field: 'phone', message: 'מספר טלפון לא תקין' }],
        },
      ],
    }
    importRoster.mockResolvedValueOnce(result)
    renderDialog()

    await userEvent.upload(screen.getByLabelText('בחירת קובץ CSV'), csvFile())

    expect(await screen.findByText('1 מתוך 2 שורות תקינות')).toBeInTheDocument()
    expect(screen.getByText('טלפון: מספר טלפון לא תקין')).toBeInTheDocument()
    expect(screen.getByText('תקין')).toBeInTheDocument()
    expect(importRoster).toHaveBeenCalledWith('t1', expect.any(File), false, true)
    expect(screen.getByRole('button', { name: 'ייבוא לקבוצה' })).toBeDisabled()
  })

  it('enables the import button only once every row is valid and the privacy box is ticked, then reports the count', async () => {
    const valid: ImportResult = {
      dryRun: true,
      saved: false,
      totalRows: 1,
      validRows: 1,
      importedCount: 0,
      rows: [{ line: 2, fullName: 'נועה כהן', phone: '+972501234567', jerseyNumber: 7, errors: [] }],
    }
    const saved: ImportResult = { ...valid, dryRun: false, saved: true, importedCount: 1 }
    importRoster.mockResolvedValueOnce(valid).mockResolvedValueOnce(saved)
    const { onImported } = renderDialog()

    await userEvent.upload(screen.getByLabelText('בחירת קובץ CSV'), csvFile())
    await screen.findByText('1 מתוך 1 שורות תקינות')
    const importButton = screen.getByRole('button', { name: 'ייבוא לקבוצה' })
    expect(importButton).toBeDisabled()

    await tickPrivacyBox()
    expect(importButton).toBeEnabled()
    await userEvent.click(importButton)

    await waitFor(() => expect(onImported).toHaveBeenCalledWith(1))
    expect(importRoster).toHaveBeenLastCalledWith('t1', expect.any(File), true, false)
  })

  it('keeps the import disabled and shows the new errors when a save comes back unsaved (a late conflict)', async () => {
    const valid: ImportResult = {
      dryRun: true,
      saved: false,
      totalRows: 1,
      validRows: 1,
      importedCount: 0,
      rows: [{ line: 2, fullName: 'נועה כהן', phone: '+972501234567', jerseyNumber: 7, errors: [] }],
    }
    const conflicted: ImportResult = {
      ...valid,
      dryRun: false,
      saved: false,
      rows: [{ ...valid.rows[0]!, errors: [{ field: 'jerseyNumber', message: 'המספר כבר תפוס' }] }],
    }
    importRoster.mockResolvedValueOnce(valid).mockResolvedValueOnce(conflicted)
    const { onImported } = renderDialog()

    await userEvent.upload(screen.getByLabelText('בחירת קובץ CSV'), csvFile())
    await screen.findByText('1 מתוך 1 שורות תקינות')
    await tickPrivacyBox()
    await userEvent.click(screen.getByRole('button', { name: 'ייבוא לקבוצה' }))

    expect(await screen.findByText('מספר חולצה: המספר כבר תפוס')).toBeInTheDocument()
    expect(onImported).not.toHaveBeenCalled()
    expect(screen.getByRole('button', { name: 'ייבוא לקבוצה' })).toBeDisabled()
  })

  it('shows the file-level error message from the server when the dry run is rejected', async () => {
    importRoster.mockRejectedValueOnce(new ApiError(400, 'bad file', 't1', { file: ['יותר מ-100 שורות'] }))
    renderDialog()

    await userEvent.upload(screen.getByLabelText('בחירת קובץ CSV'), csvFile())

    expect(await screen.findByText('יותר מ-100 שורות')).toBeInTheDocument()
  })

  it('rejects an oversized file on the client without calling the server', async () => {
    importRoster.mockResolvedValue({ dryRun: true, saved: false, totalRows: 0, validRows: 0, importedCount: 0, rows: [] })
    renderDialog()

    const big = new File([new Uint8Array(70_000)], 'big.csv', { type: 'text/csv' })
    await userEvent.upload(screen.getByLabelText('בחירת קובץ CSV'), big)

    expect(await screen.findByText('הקובץ גדול מדי (עד 64KB).')).toBeInTheDocument()
    expect(importRoster).not.toHaveBeenCalled()
  })
})
