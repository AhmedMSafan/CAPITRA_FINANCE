import { tr } from '@/shared/layout/language'
import { formatAmount } from '@/shared/format/money'

/** A consumer finance claim payment's split as one grey line (26 Dec 2026): fees · insurance · down payment, only the parts there are. */
export function claimSplit(x: { feesAmount?: number | null; insuranceAmount?: number | null; downPaymentAmount?: number | null }): string | null {
  const parts: string[] = []
  if (x.feesAmount) parts.push(`${tr('fees')} ${formatAmount(x.feesAmount)}`)
  if (x.insuranceAmount) parts.push(`${tr('insurance')} ${formatAmount(x.insuranceAmount)}`)
  if (x.downPaymentAmount) parts.push(`${tr('down payment')} ${formatAmount(x.downPaymentAmount)}`)
  return parts.length ? parts.join(' · ') : null
}
