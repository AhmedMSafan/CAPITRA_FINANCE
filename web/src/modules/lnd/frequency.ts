// "Every N week, month or year" and the early payment window (Ahmed, 15 Dec 2026), both stored as N_UNIT. The old frequency codes
// (WEEKLY, FORTNIGHTLY, MONTHLY) still read as 1_WEEK, 2_WEEK and 1_MONTH.
const OLD: Record<string, string> = { WEEKLY: '1_WEEK', FORTNIGHTLY: '2_WEEK', MONTHLY: '1_MONTH' }

export function splitCode(code: string | null | undefined, fallbackUnit: string): { n: number | null; unit: string } {
  const c = OLD[(code ?? '').toUpperCase()] ?? (code ?? '').toUpperCase()
  const [n, unit] = c.split('_')
  const num = Number(n)
  return { n: n && Number.isFinite(num) ? num : null, unit: unit || fallbackUnit }
}

export const joinCode = (n: number | null | undefined, unit: string) => (n == null || Number.isNaN(n) ? '' : `${n}_${unit}`)

/** "every month", "every 2 weeks". */
export function frequencyText(code: string | null | undefined, tr: (s: string) => string): string {
  const { n, unit } = splitCode(code, 'MONTH')
  if (n == null) return code ?? '—'
  const u = unit.toLowerCase()
  return n === 1 ? tr(`every ${u}`) : `${tr('every')} ${n} ${tr(`${u}s`)}`
}

/** "1 month before maturity", or "" for no window. */
export function windowText(code: string | null | undefined, tr: (s: string) => string): string {
  const { n, unit } = splitCode(code, 'MONTH')
  if (!n) return ''
  return `${n} ${tr(unit === 'DAY' ? 'days' : 'months')} ${tr('before maturity')}`
}

/** The schedule types (15 Dec 2026), kept in the interest method code. */
export const SCHEDULE_TYPES: Record<string, string> = {
  DECLINING: 'Equal instalment, declining balance', FLAT: 'Equal instalment, equal P & I', EQUAL_PRINCIPAL: 'Fixed principal + variable interest'
}
