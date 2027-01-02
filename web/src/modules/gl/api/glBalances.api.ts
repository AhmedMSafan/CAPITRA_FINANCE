// GL › Accounts Balance (CAPITRA page, agreed with Ahmed 17 Dec 2026, Preview 16): the balance of every account of a ledger period.
import { http } from '@/shared/api/http'

export type GlBalanceLedger = { ledgerId: number; ledgerCode: string; ledgerName: string; currencyCode: string }
export type GlBalancePeriod = { ledgerPeriodId: number; ledgerId: number; periodCode: string; periodName: string; startDate: string; endDate: string }
/** amounts Dr - Cr (debit positive); normalBalance DR or CR */
export type GlBalanceRow = {
  accountCombinationId: number; accountId: number; accountCode: string; accountName: string; accountType: string; normalBalance: string
  businessLineCode: string | null; combination: string; opening: number; debit: number; credit: number; closing: number
}
export type GlAccountBalances = { ledgers: GlBalanceLedger[]; periods: GlBalancePeriod[]; ledgerPeriodId: number | null; rows: GlBalanceRow[] }

export const glBalancesApi = {
  get: (ledgerPeriodId?: number | null) => http.get<GlAccountBalances>(`/api/gl/account-balances${ledgerPeriodId ? `?ledgerPeriodId=${ledgerPeriodId}` : ''}`)
}
