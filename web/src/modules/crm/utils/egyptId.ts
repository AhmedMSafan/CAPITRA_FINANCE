// Egyptian national ID helpers (Ahmed, 9 Dec 2026). The card photos are read by the ID card reader on our own server (tools/id-ocr,
// EasyOCR); what it reads is a suggestion that the user checks against the card before saving.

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

// the governorates, as the form lists them
export const GOVERNORATE_NAMES = [
  'Cairo', 'Alexandria', 'Giza', 'Qalyubia', 'Port Said', 'Suez', 'Damietta', 'Dakahlia', 'Sharqia', 'Kafr El Sheikh', 'Gharbia', 'Monufia',
  'Beheira', 'Ismailia', 'Beni Suef', 'Fayoum', 'Minya', 'Asyut', 'Sohag', 'Qena', 'Aswan', 'Luxor', 'Red Sea', 'New Valley', 'Matrouh',
  'North Sinai', 'South Sinai'
]
