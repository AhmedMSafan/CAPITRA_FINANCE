// Treasury Banks (api/trs/banks, agreed with Ahmed 10 Dec 2026): each bank's default rate, its three GL accounts, our current accounts at
// it, and its facilities and tranches (a tranche is the loan). Balances are read from the GL.
import { http } from '@/shared/api/http'

export type TrsRateIndexOption = { rateIndexId: number; code: string; name: string; todayPct: number | null; fromDate: string | null }
export type TrsGlOption = { code: string; name: string }
export type TrsBanksOptions = { rateIndexes: TrsRateIndexOption[]; glAccounts: TrsGlOption[]; accountTypes: string[] }

export type TrsBankListItem = { bankId: number; bankCode: string; bankName: string; isActive: boolean; facilities: number; totalDue: number; isWorkingWith: boolean }

export type TrsGlBalance = { code: string | null; name: string | null; balance: number }

export type TrsBankCurrentAccount = {
  accountId: number; accountNo: string; iban: string | null; currencyCode: string; accountTypeCode: string; glCode: string | null
  glName: string | null; balance: number; purposeEn: string | null; openingDate: string | null; isActive: boolean
}

export type TrsBankTrancheRow = {
  trancheId: number; trancheName: string; statusCode: string; releasedDate: string | null; maturityDate: string | null
  amount: number; repaid: number; outstanding: number; accountId: number | null; accountName: string | null; glTranSetId: string | null; isUsed: boolean
  interestAccrued: number; used: number; available: number
  pendingActionCode: 'ACTIVATE' | 'REVERSE' | null; pendingDate: string | null; pendingBy: string | null; canApprove: boolean; approvalWith: string | null
}

export type TrsTrancheAccrual = { date: string; outstanding: number; ratePct: number; dayBasisCode: string; interest: number; glTranSetId: string | null }

export type TrsBankFacilityRow = {
  facilityId: number; facilityRef: string; facilityStatus: string; approvedLimit: number; free: number; maturityDate: string
  isBankRateUsed: boolean; rateText: string; outstanding: number; tranches: TrsBankTrancheRow[]
  facilityTypeCode: string; startDate: string; received: number; requested: number
  limitFeePct: number | null; limitFeeBaseCode: string | null; feeDue: number
  paymentAccountId: number | null; paymentAccountName: string | null; isLocked: boolean; used: number; available: number; lines: TrsLimitLine[] | null
  approvalStatusCode: 'APPROVED' | 'NEW' | 'REJECTED'; pendingChanges: string[] | null; pendingBy: string | null; canApprove: boolean; approvalWith: string | null
}

/** A business line on a limit: its rule, its share of the approved limit, what it used and what it can still use (Ahmed, 19 Dec 2026). */
export type TrsLimitLine = {
  businessLineCode: string; businessLineName: string; rulePct: number; ruleAmount: number; breachActionCode: string; statusCode: string; used: number; available: number
}

export type TrsFeeAccrual = { date: string; feeBaseCode: string; baseAmount: number; feePct: number; fee: number; glTranSetId: string | null }

export type TrsAccountMove = { date: string; journalNo: string; description: string | null; amount: number }
export type TrsAccountHistory = { glCode: string | null; glName: string | null; opening: number; moves: TrsAccountMove[] }

export type TrsBankDetail = {
  bankId: number; bankCode: string; bankNameEn: string; bankNameAr: string; cbeCode: string | null; swiftBic: string | null
  fraRegistrationNo: string | null; relationshipManagerName: string | null; relationshipManagerEmail: string | null
  relationshipManagerPhone: string | null; kycStatus: string; kycReviewDate: string | null; kycExpiryDate: string | null; isActive: boolean
  rateTypeCode: string; rateIndexId: number | null; marginPct: number | null; fixedRatePct: number | null; interestDayBasisCode: string
  interestPaymentCode: string | null; rateText: string; allInTodayPct: number | null
  principal: TrsGlBalance; interestPayable: TrsGlBalance; interestExpenseYtd: TrsGlBalance; totalDue: number; feesPayable: TrsGlBalance
  /** one list of banks (25 Dec 2026): false for a bank kept only for cheques and refunds */
  isWorkingWith: boolean
  accounts: TrsBankCurrentAccount[]; facilities: TrsBankFacilityRow[]
}

export type TrsBankForm = {
  bankCode: string; bankNameEn: string; bankNameAr: string; cbeCode: string | null; swiftBic: string | null; fraRegistrationNo: string | null
  relationshipManagerName: string | null; relationshipManagerEmail: string | null; relationshipManagerPhone: string | null; kycStatus: string
  kycReviewDate: string | null; kycExpiryDate: string | null; isActive: boolean; rateTypeCode: string; rateIndexId: number | null
  marginPct: number | null; fixedRatePct: number | null; interestDayBasisCode: string; interestPaymentCode: string | null
  principalGlCode: string | null; interestPayableGlCode: string | null; interestExpenseGlCode: string | null; feesPayableGlCode: string | null
  isWorkingWith: boolean
}

export type TrsBankAccountForm = {
  accountNo: string; iban: string | null; currencyCode: string; accountTypeCode: string; erpAccountCode: string | null
  purposeEn: string | null; openingDate: string | null; isActive: boolean
}

const base = '/api/trs/banks'

export const trsBanksApi = {
  list: () => http.get<TrsBankListItem[]>(base),
  options: () => http.get<TrsBanksOptions>(`${base}/options`),
  get: (bankId: number) => http.get<TrsBankDetail>(`${base}/${bankId}`),
  save: (id: number | null, body: TrsBankForm) => (id ? http.put<number>(`${base}/${id}`, body) : http.post<number>(base, body)),
  activateTranche: (trancheId: number, body: { receivedDate: string; accountId: number; pickedApprover?: string | null }) => http.post<string>(`${base}/tranches/${trancheId}/activate`, body),
  fees: (facilityId: number) => http.get<TrsFeeAccrual[]>(`${base}/facilities/${facilityId}/fees`),
  accruals: (trancheId: number) => http.get<TrsTrancheAccrual[]>(`${base}/tranches/${trancheId}/accruals`),
  reverseTranche: (trancheId: number, pickedApprover: string | null = null) => http.post<string>(`${base}/tranches/${trancheId}/reverse`, { pickedApprover }),
  history: (bankId: number, accountId: number) => http.get<TrsAccountHistory>(`${base}/${bankId}/accounts/${accountId}/history`),
  createGl: (bankId: number, nameInGl: string) => http.post<string[]>(`${base}/${bankId}/gl-accounts`, { nameInGl }),
  saveAccount: (bankId: number, id: number | null, body: TrsBankAccountForm) =>
    id ? http.put<number>(`${base}/${bankId}/accounts/${id}`, body) : http.post<number>(`${base}/${bankId}/accounts`, body)
}

/** "CBE corridor · 21.25% from 01 Nov 2026" for the base rate list. */
export const rateIndexLabel = (o: TrsRateIndexOption, fmt: (d: string) => string) =>
  o.todayPct === null ? `${o.name} · no rate for today` : `${o.name} · ${o.todayPct}%${o.fromDate ? ` from ${fmt(o.fromDate)}` : ''}`
