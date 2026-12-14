// Reading a bank statement on Cheques Collection (Ahmed, 13 Dec 2026, stmt-preview): Excel (.xlsx), CSV or PDF, read in the browser.
// Each line of the statement becomes its cells; a deposited cheque is matched by its number, then a returned/unpaid line makes it
// Bounced and a line with its amount makes it Collected. Nothing leaves the browser; the user checks and applies as before.

export type StatementRow = { cells: string[]; text: string; date: string | null }
export type ChequeMatch = { status: 'COLLECTED' | 'BOUNCED' | 'MISMATCH'; date: string | null; amount: number | null; reasonText: string | null }

const ARABIC_DIGITS = '٠١٢٣٤٥٦٧٨٩'
const latin = (s: string) => s.replace(/[٠-٩]/g, (d) => String(ARABIC_DIGITS.indexOf(d))).replace(/٫/g, '.').replace(/٬/g, ',')

function dateOf(text: string): string | null {
  const iso = /\b(20\d{2})-(\d{2})-(\d{2})\b/.exec(text)
  if (iso) return `${iso[1]}-${iso[2]}-${iso[3]}`
  const dmy = /\b(\d{1,2})[/.-](\d{1,2})[/.-](20\d{2})\b/.exec(text)
  if (!dmy) return null
  const d = Number(dmy[1])
  const m = Number(dmy[2])
  if (m < 1 || m > 12 || d < 1 || d > 31) return null
  return `${dmy[3]}-${String(m).padStart(2, '0')}-${String(d).padStart(2, '0')}`
}

function row(cells: string[]): StatementRow {
  const clean = cells.map((c) => latin(c).trim()).filter((c) => c !== '')
  const text = clean.join(' | ')
  return { cells: clean, text, date: dateOf(text) }
}

/** An Excel date serial (days since 1899-12-30) as dd/mm/yyyy, so it reads like the other dates. */
function excelDate(n: number): string {
  const d = new Date(Date.UTC(1899, 11, 30) + Math.round(n) * 86400000)
  return `${String(d.getUTCDate()).padStart(2, '0')}/${String(d.getUTCMonth() + 1).padStart(2, '0')}/${d.getUTCFullYear()}`
}

async function xlsxRows(file: File): Promise<StatementRow[]> {
  const { unzipSync, strFromU8 } = await import('fflate')
  const zip = unzipSync(new Uint8Array(await file.arrayBuffer()))
  const xml = (name: string) => (zip[name] ? new DOMParser().parseFromString(strFromU8(zip[name]!), 'application/xml') : null)
  const shared = [...(xml('xl/sharedStrings.xml')?.getElementsByTagName('si') ?? [])].map((si) =>
    [...si.getElementsByTagName('t')].map((t) => t.textContent ?? '').join(''))
  // date-formatted cells: the number formats of the styles (14-22 are dates, or a custom format with d/m/y)
  const styles = xml('xl/styles.xml')
  const customDates = new Set([...(styles?.getElementsByTagName('numFmt') ?? [])]
    .filter((f) => /[dmy]/i.test(f.getAttribute('formatCode') ?? '') && !/[#0]/.test(f.getAttribute('formatCode') ?? ''))
    .map((f) => Number(f.getAttribute('numFmtId'))))
  const xfs = [...(styles?.getElementsByTagName('cellXfs')[0]?.getElementsByTagName('xf') ?? [])].map((x) => Number(x.getAttribute('numFmtId') ?? 0))
  const isDate = (s: string | null) => {
    const f = xfs[Number(s ?? -1)]
    return f != null && ((f >= 14 && f <= 22) || customDates.has(f))
  }
  const sheetName = Object.keys(zip).filter((n) => /^xl\/worksheets\/sheet\d+\.xml$/.test(n)).sort()[0]
  const sheet = sheetName ? xml(sheetName) : null
  if (!sheet) return []
  const col = (ref: string) => [...(ref.match(/^[A-Z]+/)?.[0] ?? 'A')].reduce((t, ch) => t * 26 + ch.charCodeAt(0) - 64, 0) - 1
  return [...sheet.getElementsByTagName('row')].map((r) => {
    const cells: string[] = []
    for (const c of r.getElementsByTagName('c')) {
      const type = c.getAttribute('t')
      const v = c.getElementsByTagName('v')[0]?.textContent ?? ''
      const value = type === 's' ? (shared[Number(v)] ?? '')
        : type === 'inlineStr' ? [...c.getElementsByTagName('t')].map((t) => t.textContent ?? '').join('')
          : v !== '' && isDate(c.getAttribute('s')) ? excelDate(Number(v)) : v
      cells[col(c.getAttribute('r') ?? 'A')] = value
    }
    return row([...cells].map((x) => x ?? ''))
  }).filter((r) => r.cells.length > 0)
}

function csvRows(text: string): StatementRow[] {
  return text.split(/\r?\n/).filter((l) => l.trim()).map((l) => {
    const cells: string[] = []
    let cur = ''
    let quoted = false
    for (const ch of l) {
      if (ch === '"') quoted = !quoted
      else if ((ch === ',' || ch === ';' || ch === '\t') && !quoted) { cells.push(cur); cur = '' }
      else cur += ch
    }
    cells.push(cur)
    return row(cells)
  })
}

async function pdfRows(file: File): Promise<StatementRow[]> {
  const pdfjs = await import('pdfjs-dist')
  const worker = await import('pdfjs-dist/build/pdf.worker.min.mjs?url')
  pdfjs.GlobalWorkerOptions.workerSrc = worker.default
  const doc = await pdfjs.getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise
  const rows: StatementRow[] = []
  for (let n = 1; n <= doc.numPages; n++) {
    const page = await doc.getPage(n)
    const content = await page.getTextContent()
    // the text items of one line share their height on the page
    const lines = new Map<number, { x: number; s: string }[]>()
    for (const it of content.items) {
      if (!('str' in it) || !it.str.trim()) continue
      const y = Math.round(it.transform[5] / 3)
      const line = lines.get(y) ?? []
      line.push({ x: it.transform[4], s: it.str })
      lines.set(y, line)
    }
    for (const y of [...lines.keys()].sort((a, b) => b - a)) rows.push(row(lines.get(y)!.sort((a, b) => a.x - b.x).map((i) => i.s)))
  }
  return rows
}

/** The statement's lines, whatever its kind: Excel, CSV or PDF. */
export async function statementRows(file: File): Promise<StatementRow[]> {
  if (/\.xlsx$/i.test(file.name)) return xlsxRows(file)
  if (/\.pdf$/i.test(file.name) || file.type === 'application/pdf') return pdfRows(file)
  return csvRows(await file.text())
}

const RETURNED = /unpaid|return|bounc|reject|dishono|مرتجع|ارتجاع|غير مدفوع|مرفوض/i
const CHARGE = /charge|fee|commission|عمولة|مصاريف|رسوم/i
const amountOf = (s: string) => {
  const t = s.replace(/[,\s]/g, '')
  return /^\d+(\.\d{1,2})?$/.test(t) ? Number(t) : null
}

/** Whether the statement is for the account: its number appears on it (also inside an IBAN). */
export function hasAccount(rows: StatementRow[], accountNo: string): boolean {
  const digits = accountNo.replace(/\D/g, '')
  return digits.length >= 6 && rows.some((r) => r.text.replace(/[\s-]/g, '').includes(digits))
}

/** The statement's line for a cheque: returned (Bounced), with its amount (Collected), or another amount (Mismatch); null when not on it. */
export function matchCheque(rows: StatementRow[], chequeNo: string, amount: number): ChequeMatch | null {
  const no = chequeNo.replace(/\D/g, '').replace(/^0+/, '')
  if (!no) return null
  // a cheque number with letters or dashes (CHQ-2026-300011, 14 Dec 2026): the statement may show it whole, or only its last part
  // (the serial, 300011) as banks often print
  const serial = (chequeNo.match(/\d+/g) ?? []).at(-1)?.replace(/^0+/, '') ?? ''
  const isMine = (c: string) => c.replace(/\D/g, '').replace(/^0+/, '') === no
    || (c.match(/\d+/g) ?? []).some((d) => { const x = d.replace(/^0+/, ''); return x === no || (serial.length >= 4 && x === serial) })
  const mine = rows.filter((r) => r.cells.some(isMine) && !CHARGE.test(r.text))
  const back = mine.find((r) => RETURNED.test(r.text))
  if (back) return { status: 'BOUNCED', date: back.date, amount: null, reasonText: back.text }
  for (const r of mine) {
    const amounts = r.cells.filter((c) => !isMine(c)).map(amountOf).filter((a): a is number => a != null && a > 0)
    if (amounts.some((a) => Math.abs(a - amount) < 0.005)) return { status: 'COLLECTED', date: r.date, amount, reasonText: null }
    const other = amounts.find((a) => a !== Math.trunc(a) || a >= 1)
    if (other != null) return { status: 'MISMATCH', date: r.date, amount: other, reasonText: null }
  }
  return null
}
