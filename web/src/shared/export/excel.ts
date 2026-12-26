// A list to an Excel file (22 Dec 2026): one sheet, the navy header row of the list style, the columns sized to their text.
export type ExcelColumn = { header: string; width?: number; amount?: boolean }

export async function downloadExcel(fileName: string, sheetName: string, columns: ExcelColumn[], rows: (string | number | null)[][]): Promise<void> {
  const ExcelJS = (await import('exceljs')).default
  const book = new ExcelJS.Workbook()
  const sheet = book.addWorksheet(sheetName.slice(0, 31))
  sheet.columns = columns.map((c) => ({ header: c.header, width: c.width ?? Math.max(12, c.header.length + 4) }))
  const head = sheet.getRow(1)
  head.font = { bold: true, color: { argb: 'FFFFFFFF' } }
  head.fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: 'FF2B4C7E' } }
  for (const r of rows) sheet.addRow(r.map((v) => v ?? ''))
  columns.forEach((c, i) => { if (c.amount) sheet.getColumn(i + 1).numFmt = '#,##0.00' })
  sheet.views = [{ state: 'frozen', ySplit: 1 }]
  const data = await book.xlsx.writeBuffer()
  const url = URL.createObjectURL(new Blob([data], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }))
  const a = document.createElement('a')
  a.href = url
  a.download = fileName.endsWith('.xlsx') ? fileName : `${fileName}.xlsx`
  a.click()
  URL.revokeObjectURL(url)
}
