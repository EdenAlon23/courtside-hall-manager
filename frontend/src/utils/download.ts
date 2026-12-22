/** Saves JSON as a file through a temporary object URL (works under the strict same-origin CSP). */
export function downloadJson(data: unknown, fileName: string) {
  downloadBlob(new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }), fileName)
}

/** RFC 4180 quoting: a field is wrapped in quotes, with any quote inside doubled, only when it needs it. */
function quoteCsvField(field: string): string {
  return /[",\r\n]/.test(field) ? `"${field.replace(/"/g, '""')}"` : field
}

/** Rows of plain strings to comma-separated, CRLF-terminated CSV text. */
export function toCsv(rows: string[][]): string {
  return rows.map((row) => row.map(quoteCsvField).join(',')).join('\r\n')
}

/** Saves rows as a CSV file with a UTF-8 BOM, so Excel shows Hebrew correctly instead of garbling it. */
export function downloadCsv(rows: string[][], fileName: string) {
  downloadBlob(new Blob(['\uFEFF', toCsv(rows)], { type: 'text/csv;charset=utf-8;' }), fileName)
}

function downloadBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  document.body.append(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
