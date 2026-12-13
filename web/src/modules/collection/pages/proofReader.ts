// Reading a proof of payment (Ahmed, 12 Dec 2026): the text of the deposit slip or bank advice is read in the browser (OCR for an image or
// a scanned PDF, the PDF's own text otherwise), then our account number, the amount, the value date and the reference are looked for.
// Nothing leaves the browser and nothing is fetched from the internet.

export type ProofAccount = { accountId: number; accountNo: string }
export type ProofFinding = { accountId: number | null; accountNo: string | null; amount: number | null; valueDate: string | null; reference: string | null }

const ARABIC_DIGITS = '٠١٢٣٤٥٦٧٨٩'
const latin = (s: string) => s.replace(/[٠-٩]/g, (d) => String(ARABIC_DIGITS.indexOf(d))).replace(/٫/g, '.').replace(/٬/g, ',')

async function pdfText(file: File): Promise<{ text: string; canvas: HTMLCanvasElement | null }> {
  const pdfjs = await import('pdfjs-dist')
  const worker = await import('pdfjs-dist/build/pdf.worker.min.mjs?url')
  pdfjs.GlobalWorkerOptions.workerSrc = worker.default
  const doc = await pdfjs.getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise
  const page = await doc.getPage(1)
  const content = await page.getTextContent()
  const text = content.items.map((i) => ('str' in i ? i.str : '')).join('\n')
  if (text.replace(/\s/g, '').length > 20) return { text, canvas: null }
  // a scanned PDF: its first page as a picture for the OCR
  const viewport = page.getViewport({ scale: 2 })
  const canvas = document.createElement('canvas')
  canvas.width = viewport.width
  canvas.height = viewport.height
  await page.render({ canvasContext: canvas.getContext('2d')!, viewport }).promise
  return { text: '', canvas }
}

async function ocr(image: File | HTMLCanvasElement): Promise<string> {
  const { createWorker } = await import('tesseract.js')
  // the engine and its English and Arabic data are served by CAPITRA itself (public/ocr, copied by scripts/copy-ocr.mjs)
  const base = `${import.meta.env.BASE_URL}ocr`
  const worker = await createWorker(['eng', 'ara'], 1, { workerPath: `${base}/worker.min.js`, corePath: base, langPath: base })
  try {
    return (await worker.recognize(image)).data.text
  } finally {
    await worker.terminate()
  }
}

/** A picture of the proof to show while it is read: the image itself, or the first page of the PDF. */
export async function proofPicture(file: File): Promise<string> {
  if (!(file.type === 'application/pdf' || /\.pdf$/i.test(file.name))) return URL.createObjectURL(file)
  const pdfjs = await import('pdfjs-dist')
  const worker = await import('pdfjs-dist/build/pdf.worker.min.mjs?url')
  pdfjs.GlobalWorkerOptions.workerSrc = worker.default
  const doc = await pdfjs.getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise
  const page = await doc.getPage(1)
  const viewport = page.getViewport({ scale: 1.5 })
  const canvas = document.createElement('canvas')
  canvas.width = viewport.width
  canvas.height = viewport.height
  await page.render({ canvasContext: canvas.getContext('2d')!, viewport }).promise
  return trimmed(canvas).toDataURL('image/png')
}

/** The page without its empty white margins, so the slip fills the picture. */
function trimmed(canvas: HTMLCanvasElement): HTMLCanvasElement {
  const ctx = canvas.getContext('2d')!
  const { width, height } = canvas
  const px = ctx.getImageData(0, 0, width, height).data
  let top = height, left = width, right = -1, bottom = -1
  for (let y = 0; y < height; y++)
    for (let x = 0; x < width; x++) {
      const i = (y * width + x) * 4
      if (px[i]! < 235 || px[i + 1]! < 235 || px[i + 2]! < 235) {
        if (y < top) top = y
        if (y > bottom) bottom = y
        if (x < left) left = x
        if (x > right) right = x
      }
    }
  if (right < 0) return canvas
  const pad = 12
  const x0 = Math.max(0, left - pad), y0 = Math.max(0, top - pad)
  const w = Math.min(width, right + pad) - x0, h = Math.min(height, bottom + pad) - y0
  const out = document.createElement('canvas')
  out.width = w
  out.height = h
  out.getContext('2d')!.drawImage(canvas, x0, y0, w, h, 0, 0, w, h)
  return out
}

/** The text of the proof: the PDF's own text, else OCR of the image or of the PDF's first page. */
export async function proofText(file: File): Promise<string> {
  if (file.type === 'application/pdf' || /\.pdf$/i.test(file.name)) {
    const { text, canvas } = await pdfText(file)
    return text || (canvas ? await ocr(canvas) : '')
  }
  return ocr(file)
}

function amountOf(lines: string[]): number | null {
  const money = /(\d{1,3}(?:,\d{3})+|\d+)\.\d{2}\b/g
  const values = (s: string) => [...s.matchAll(money)].map((m) => Number(m[0].replace(/,/g, '')))
  // the line that says amount (or the one after it, as on a two-column slip) first, else the largest amount on the proof
  const at = lines.findIndex((l) => /amount|مبلغ|المبلغ/i.test(l) && !/words|بالحروف/i.test(l))
  const near = at < 0 ? [] : [...values(lines[at]!), ...values(lines[at + 1] ?? '')]
  const all = near.length ? near : lines.flatMap(values)
  return all.length ? (near.length ? all[0]! : Math.max(...all)) : null
}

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

function referenceOf(lines: string[]): string | null {
  const at = lines.findIndex((l) => /ref|reference|مرجع|رقم العملية/i.test(l))
  if (at < 0) return null
  // on the same line, else on the next one
  for (const line of [lines[at]!, lines[at + 1] ?? '']) {
    const tokens = line.split(/[\s:]+/).filter((t) => /\d/.test(t) && t.length >= 4)
    if (tokens.length) return tokens[tokens.length - 1]!
  }
  return null
}

/** What the proof says: which of our accounts it was paid into, the amount, the value date and the reference. */
export function readProof(rawText: string, accounts: ProofAccount[]): ProofFinding {
  const text = latin(rawText)
  const lines = text.split(/\r?\n/).map((l) => l.trim()).filter(Boolean)
  const digits = text.replace(/[\s-]/g, '')
  // the longest of our account numbers found on the proof
  const found = accounts
    .map((a) => ({ a, n: a.accountNo.replace(/\D/g, '') }))
    .filter((x) => x.n.length >= 6 && digits.includes(x.n))
    .sort((x, y) => y.n.length - x.n.length)[0]
  return {
    accountId: found?.a.accountId ?? null,
    accountNo: found?.a.accountNo ?? null,
    amount: amountOf(lines),
    valueDate: dateOf(text),
    reference: referenceOf(lines)
  }
}
