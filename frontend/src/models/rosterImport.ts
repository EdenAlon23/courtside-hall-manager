/** One of the fields the roster-import validator can attach an error to (see the API contract). */
export type ImportField = 'fullName' | 'phone' | 'jerseyNumber' | 'email' | 'birthDate' | 'guardianName' | 'guardianPhone'

export interface ImportRowError {
  field: ImportField
  /** Already in the UI's language: the server answers in Accept-Language, like every other server message. */
  message: string
}

/** One player row from the uploaded file, in file order. `line` is where the row starts; the header is line 1. */
export interface ImportRow {
  line: number
  fullName: string
  /** Normalized E.164 when valid, as written in the file when it is not. */
  phone: string
  jerseyNumber: number | null
  errors: ImportRowError[]
}

/** Mirrors the response of POST /teams/{id}/players/import. */
export interface ImportResult {
  dryRun: boolean
  saved: boolean
  totalRows: number
  validRows: number
  importedCount: number
  rows: ImportRow[]
}
