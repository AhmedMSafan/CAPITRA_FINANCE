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

// governorates as written in an address, to the names the form uses
const GOV_AR: [RegExp, string][] = [
  [/القاهرة|القاهره/, 'Cairo'], [/الإسكندرية|الاسكندرية|الاسكندريه/, 'Alexandria'], [/الجيزة|الجيزه/, 'Giza'], [/القليوبية|القليوبيه/, 'Qalyubia'],
  [/بورسعيد|بور سعيد/, 'Port Said'], [/السويس/, 'Suez'], [/دمياط/, 'Damietta'], [/الدقهلية|الدقهليه/, 'Dakahlia'], [/الشرقية|الشرقيه/, 'Sharqia'],
  [/كفر الشيخ/, 'Kafr El Sheikh'], [/الغربية|الغربيه/, 'Gharbia'], [/المنوفية|المنوفيه/, 'Monufia'], [/البحيرة|البحيره/, 'Beheira'],
  [/الإسماعيلية|الاسماعيلية|الاسماعيليه/, 'Ismailia'], [/بني سويف/, 'Beni Suef'], [/الفيوم/, 'Fayoum'], [/المنيا/, 'Minya'], [/أسيوط|اسيوط/, 'Asyut'],
  [/سوهاج/, 'Sohag'], [/قنا/, 'Qena'], [/أسوان|اسوان/, 'Aswan'], [/الأقصر|الاقصر/, 'Luxor'], [/البحر الأحمر|البحر الاحمر/, 'Red Sea'],
  [/الوادي الجديد/, 'New Valley'], [/مطروح/, 'Matrouh'], [/شمال سيناء/, 'North Sinai'], [/جنوب سيناء/, 'South Sinai']
]
export const GOVERNORATE_NAMES = [...new Set(GOV_AR.map(([, n]) => n))]

export type EgyptIdReading = {
  nationalId: string | null; nameAr: string | null; address: string | null; governorate: string | null; facts: EgyptIdFacts | null; text: string
}

/** True when the text is at least the given number of Arabic words of 2 letters or more, and mostly letters. */
function wordy(text: string, words: number): boolean {
  const w = text.split(/[\s,،\-/]+/).filter((x) => /^[\u0621-\u064A]{2,}$/.test(x))
  const letters = (text.match(/[\u0621-\u064A]/g) ?? []).length
  return w.length >= words && letters >= Math.max(4, text.replace(/\s/g, '').length * 0.7)
}

/** The card's lines without the header, each with Arabic letters, digits and the usual separators only. */
function cardLines(text: string): string[] {
  return text.split(/\r?\n/)
    .map((l) => l.replace(/[^\u0621-\u064A\u0660-\u06690-9\s,،\-/]/g, ' ').replace(/\s+/g, ' ').trim())
    .filter((l) => l.length >= 2)
    .filter((l) => !l.split(' ').some((w) => HEADER.includes(w)))
}

/**
 * Reads the OCR text of the card's front: the national ID is the 14 digits starting with 2 or 3 (spaces between the digits allowed);
 * the name is the first two lines of Arabic words under the header (first name, then the rest of the name); the address is the lines
 * after the name, up to the ID number, and its governorate is the one it names.
 */
export function readEgyptId(text: string): EgyptIdReading {
  const compact = toLatinDigits(text).replace(/[ \t]/g, '')
  const id = /(?<!\d)([23]\d{13})(?!\d)/.exec(compact)?.[1] ?? null
  const lines = cardLines(text)
  const isId = (l: string) => /\d{6,}/.test(toLatinDigits(l).replace(/\s/g, ''))
  const nameIdx: number[] = []
  lines.forEach((l, i) => { if (nameIdx.length < 2 && !/[0-9٠-٩]/.test(l)) nameIdx.push(i) })
  const name = nameIdx.map((i) => lines[i]).join(' ').trim()
  const after = nameIdx.length ? lines.slice(nameIdx[nameIdx.length - 1]! + 1) : []
  const addressLines: string[] = []
  for (const l of after) {
    if (isId(l) || addressLines.length === 2) break
    addressLines.push(l)
  }
  const address = addressLines.join('، ').trim()
  const governorate = GOV_AR.find(([re]) => re.test(address))?.[1] ?? null
  // a name or address is trusted only when the national ID was read from the same photo, and it looks like words, not noise
  const trusted = !!idFacts(id)
  return {
    nationalId: trusted ? id : null, nameAr: trusted && wordy(name, 3) ? name : null, address: trusted && wordy(address, 2) ? address : null,
    governorate: trusted ? governorate : null, facts: idFacts(id), text
  }
}

export type EgyptIdBackReading = {
  occupation: string | null; gender: 'MALE' | 'FEMALE' | null; religion: 'MUSLIM' | 'CHRISTIAN' | null
  maritalStatus: 'SINGLE' | 'MARRIED' | 'DIVORCED' | 'WIDOWED' | null; expiryDate: string | null; text: string
}

const BACK_WORDS = /ذكر|انثى|أنثى|انثي|مسلم|مسيحي|متزوج|اعزب|أعزب|عزباء|مطلق|ارمل|أرمل|البطاقة|سارية|ساريه|حتى|الزوج|زوج/

/**
 * Reads the OCR text of the card's back: gender (ذكر / أنثى), religion (مسلم / مسيحي), marital status (أعزب, متزوج, مطلق, أرمل),
 * the card's expiry (the latest date on it, "البطاقة سارية حتى"), and the occupation: the first line of words before those.
 */
export function readEgyptIdBack(text: string): EgyptIdBackReading {
  const t = text.replace(/\s+/g, ' ')
  const gender = /أنثى|انثى|انثي/.test(t) ? 'FEMALE' : /ذكر/.test(t) ? 'MALE' : null
  const religion = /مسيحي/.test(t) ? 'CHRISTIAN' : /مسلم/.test(t) ? 'MUSLIM' : null
  const maritalStatus = /متزوج/.test(t) ? 'MARRIED' : /مطلق/.test(t) ? 'DIVORCED' : /أرمل|ارمل/.test(t) ? 'WIDOWED' : /أعزب|اعزب|عزباء|آنسة|انسة/.test(t) ? 'SINGLE' : null
  const dates = [...toLatinDigits(text).matchAll(/(\d{4})\s*[/\-.]\s*(\d{1,2})\s*[/\-.]\s*(\d{1,2})|(\d{1,2})\s*[/\-.]\s*(\d{1,2})\s*[/\-.]\s*(\d{4})/g)]
    .map((m) => (m[1] ? [Number(m[1]), Number(m[2]), Number(m[3])] : [Number(m[6]), Number(m[5]), Number(m[4])]))
    .filter(([y, mo, d]) => y! >= 2000 && y! <= 2100 && mo! >= 1 && mo! <= 12 && d! >= 1 && d! <= 31)
    .map(([y, mo, d]) => `${y}-${String(mo).padStart(2, '0')}-${String(d).padStart(2, '0')}`)
    .sort()
  const expiryDate = dates.length ? dates[dates.length - 1]! : null
  // the job is trusted only when the card's other words were found too (the photo was read, not noise)
  const found = [gender, religion, maritalStatus, expiryDate].filter(Boolean).length
  const occupation = found >= 2 ? cardLines(text).find((l) => !/[0-9٠-٩]/.test(l) && !BACK_WORDS.test(l) && wordy(l, 1)) ?? null : null
  return { occupation, gender, religion, maritalStatus, expiryDate, text }
}

type OcrImage = Blob | string | HTMLCanvasElement
type TesseractWorker = { recognize: (image: OcrImage) => Promise<{ data: { text: string } }>; terminate: () => Promise<unknown> }
type TesseractLib = { createWorker: (langs: string, oem?: number, options?: { errorHandler?: (e: unknown) => void }) => Promise<TesseractWorker> }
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

// one worker is kept for the page, so the Arabic and English language files load once
let worker: Promise<TesseractWorker> | null = null
function getWorker(): Promise<TesseractWorker> {
  worker ??= tesseract().then((lib) => lib.createWorker('ara+eng', 1, { errorHandler: () => resetWorker() })).catch((e: unknown) => {
    worker = null
    throw e
  })
  return worker
}
function resetWorker() {
  const w = worker
  worker = null
  void w?.then((x) => x.terminate()).catch(() => undefined)
}

/** Stops waiting after the given seconds: a stuck read ends with a message instead of reading forever. */
function within<T>(p: Promise<T>, seconds: number): Promise<T> {
  return new Promise<T>((resolve, reject) => {
    const t = setTimeout(() => {
      resetWorker()
      reject(new Error('Reading the card took too long. Try a smaller, sharper photo, or enter the details by hand.'))
    }, seconds * 1000)
    p.then((v) => { clearTimeout(t); resolve(v) }, (e: unknown) => { clearTimeout(t); reject(e) })
  })
}

/**
 * The photo made ready for reading: at most 1600 px on its longest side (phone photos are far bigger and read slowly),
 * grey with more contrast, and turned by the given angle (a card photographed sideways is read turned).
 */
async function prepare(file: Blob, turn: 0 | 90 | 180 | 270): Promise<HTMLCanvasElement> {
  const img = await createImageBitmap(file)
  const scale = Math.min(1, 1600 / Math.max(img.width, img.height))
  const w = Math.round(img.width * scale)
  const h = Math.round(img.height * scale)
  const side = turn === 90 || turn === 270
  const c = document.createElement('canvas')
  c.width = side ? h : w
  c.height = side ? w : h
  const g = c.getContext('2d')!
  g.filter = 'grayscale(1) contrast(1.4)'
  g.translate(c.width / 2, c.height / 2)
  g.rotate((turn * Math.PI) / 180)
  g.drawImage(img, -w / 2, -h / 2, w, h)
  img.close()
  return c
}

/** The angles to try: a card is wider than tall, so a photo taller than wide is tried turned first. */
async function turns(file: Blob): Promise<(0 | 90 | 180 | 270)[]> {
  const img = await createImageBitmap(file)
  const tall = img.height > img.width
  img.close()
  return tall ? [90, 270, 0, 180] : [0, 180, 90, 270]
}

/** The OCR text of a photo, read in the browser. */
export async function ocrText(file: Blob, turn: 0 | 90 | 180 | 270 = 0): Promise<string> {
  const w = await within(getWorker(), 90)
  return (await within(w.recognize(await prepare(file, turn)), 60)).data.text
}

/** Reads a photo of the card's front in the browser, turning it until the national ID is found. */
export async function ocrEgyptId(file: Blob): Promise<EgyptIdReading> {
  let best: EgyptIdReading | null = null
  const score = (r: EgyptIdReading) => (r.nationalId ? 4 : 0) + (r.nameAr ? 2 : 0) + (r.address ? 1 : 0)
  for (const t of await turns(file)) {
    const r = readEgyptId(await ocrText(file, t))
    if (!best || score(r) > score(best)) best = r
    if (r.nationalId) break
  }
  return best!
}

/** Reads a photo of the card's back in the browser, turning it until its words are found. */
export async function ocrEgyptIdBack(file: Blob): Promise<EgyptIdBackReading> {
  let best: EgyptIdBackReading | null = null
  const score = (r: EgyptIdBackReading) => [r.gender, r.religion, r.maritalStatus, r.expiryDate, r.occupation].filter(Boolean).length
  for (const t of await turns(file)) {
    const r = readEgyptIdBack(await ocrText(file, t))
    if (!best || score(r) > score(best)) best = r
    if (score(r) >= 3) break
  }
  return best!
}
