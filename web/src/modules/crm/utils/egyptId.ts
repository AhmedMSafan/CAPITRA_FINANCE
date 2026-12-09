// Reading an Egyptian national ID card (Ahmed, 9 Dec 2026): OCR runs in the user's browser (Tesseract.js, Arabic + English), so the
// photo is not sent to any provider. What it reads is a suggestion: the user checks it against the card before saving.

const AR_DIGITS = '٠١٢٣٤٥٦٧٨٩'
const FA_DIGITS = '۰۱۲۳۴۵۶۷۸۹'

/** Arabic-Indic (and Persian) digits to 0-9. */
export function toLatinDigits(s: string): string {
  return s.replace(/[٠-٩۰-۹]/g, (d) => String(AR_DIGITS.includes(d) ? AR_DIGITS.indexOf(d) : FA_DIGITS.indexOf(d)))
}

const GOVERNORATES: Record<string, string> = {
  '01': 'Cairo', '02': 'Alexandria', '03': 'Port Said', '04': 'Suez', '11': 'Damietta', '12': 'Dakahlia', '13': 'Sharqia', '14': 'Qalyubia',
  '15': 'Kafr El Sheikh', '16': 'Gharbia', '17': 'Monufia', '18': 'Beheira', '19': 'Ismailia', '21': 'Giza', '22': 'Beni Suef', '23': 'Fayoum',
  '24': 'Minya', '25': 'Asyut', '26': 'Sohag', '27': 'Qena', '28': 'Aswan', '29': 'Luxor', '31': 'Red Sea', '32': 'New Valley', '33': 'Matrouh',
  '34': 'North Sinai', '35': 'South Sinai', '88': 'Born outside Egypt'
}

export type EgyptIdFacts = { birthDate: string; age: number; gender: 'Male' | 'Female'; governorate: string | null }

/** What a 14-digit national ID says: birth date (century digit 2 = 1900s, 3 = 2000s, then YYMMDD), gender (13th digit), governorate (8th-9th). */
export function idFacts(id: string | null | undefined, today = new Date()): EgyptIdFacts | null {
  const n = toLatinDigits((id ?? '').trim())
  if (!/^[23]\d{13}$/.test(n)) return null
  const y = (n[0] === '2' ? 1900 : 2000) + Number(n.slice(1, 3))
  const m = Number(n.slice(3, 5))
  const d = Number(n.slice(5, 7))
  const date = new Date(Date.UTC(y, m - 1, d))
  if (m < 1 || m > 12 || date.getUTCMonth() !== m - 1 || date.getUTCDate() !== d) return null
  let age = today.getFullYear() - y
  if (today.getMonth() + 1 < m || (today.getMonth() + 1 === m && today.getDate() < d)) age--
  return {
    birthDate: `${y}-${String(m).padStart(2, '0')}-${String(d).padStart(2, '0')}`,
    age,
    gender: Number(n[12]) % 2 === 1 ? 'Male' : 'Female',
    governorate: GOVERNORATES[n.slice(7, 9)] ?? null
  }
}

// words of the card's header, never part of the name
const HEADER = ['جمهورية', 'مصر', 'العربية', 'بطاقة', 'تحقيق', 'الشخصية', 'الشخصيه', 'جمهوريه', 'العربيه']

export type EgyptIdReading = { nationalId: string | null; nameAr: string | null; facts: EgyptIdFacts | null; text: string }

/**
 * Reads the OCR text of the card's front: the national ID is the 14 digits starting with 2 or 3 (spaces between the digits allowed);
 * the name is the first two Arabic lines under the header (first name, then the rest of the name).
 */
export function readEgyptId(text: string): EgyptIdReading {
  const latin = toLatinDigits(text)
  const compact = latin.replace(/[ \t]/g, '')
  const id = /(?<!\d)([23]\d{13})(?!\d)/.exec(compact)?.[1] ?? null
  const nameLines = text.split(/\r?\n/)
    .map((l) => l.replace(/[^ء-ي\s]/g, ' ').replace(/\s+/g, ' ').trim())
    .filter((l) => l.length >= 2 && !/[0-9٠-٩]/.test(l))
    .filter((l) => !l.split(' ').some((w) => HEADER.includes(w)))
  const name = nameLines.slice(0, 2).join(' ').trim()
  return { nationalId: id, nameAr: name.length >= 3 ? name : null, facts: idFacts(id), text }
}

type TesseractWorker = { recognize: (image: File | string) => Promise<{ data: { text: string } }>; terminate: () => Promise<unknown> }
type TesseractLib = { createWorker: (langs: string) => Promise<TesseractWorker> }
const TESSERACT_URL = 'https://cdn.jsdelivr.net/npm/tesseract.js@5.1.1/dist/tesseract.min.js'
let loading: Promise<TesseractLib> | null = null

/** Loads Tesseract.js once (from the CDN; to host it on our own server later, change TESSERACT_URL and its language files). */
function tesseract(): Promise<TesseractLib> {
  const w = window as unknown as { Tesseract?: TesseractLib }
  if (w.Tesseract) return Promise.resolve(w.Tesseract)
  loading ??= new Promise<TesseractLib>((resolve, reject) => {
    const s = document.createElement('script')
    s.src = TESSERACT_URL
    s.async = true
    s.onload = () => (w.Tesseract ? resolve(w.Tesseract) : reject(new Error('The OCR library did not load.')))
    s.onerror = () => {
      loading = null
      reject(new Error('The OCR library could not be loaded. Check the internet connection, or enter the details by hand.'))
    }
    document.head.appendChild(s)
  })
  return loading
}

/** Reads a photo of the card's front in the browser. */
export async function ocrEgyptId(file: File): Promise<EgyptIdReading> {
  const lib = await tesseract()
  const worker = await lib.createWorker('ara+eng')
  try {
    const { data } = await worker.recognize(file)
    return readEgyptId(data.text)
  } finally {
    await worker.terminate()
  }
}
