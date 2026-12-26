// Treasury › Transaction Posting (api/trs/transaction-posting; the Transactions module until 18 Dec 2026): built-in transaction types with fixed GL entries; one user saves, another approves.
import { http } from '@/shared/api/http'

export type TrsPostingType = { code: string; name: string; glCode: string; glName: string | null; isMoneyIn: boolean }
export type TrsPostingAccount = {
  accountId: number; bankId: number; bankName: string; accountNo: string; purpose: string | null; currencyCode: string; balance: number
  glCode: string | null; glName: string | null
}
export type TrsPostingOptions = {
  businessDate: string; types: TrsPostingType[]; accounts: TrsPostingAccount[]
  /** What is owed to the insurer now, 230803 (16 Dec 2026). */
  insurancePayable: number
  /** the lawyers with legal fees due to them (Legal fees to lawyer) */
  lawyers?: TrsLawyerDue[]
}
export type TrsPostingRow = {
  transactionId: number; transactionNo: string; typeCode: string; typeName: string; accountId: number; bankName: string; accountNo: string
  purpose: string | null; currencyCode: string; amount: number; valueDate: string; reference: string; note: string | null; statusCode: string
  createdBy: string; decidedBy: string | null; rejectReason: string | null; glTranSetId: string | null; canDecide: boolean; approvalWith: string | null
  /** Legal fees to lawyer: the lawyer paid */
  lawyerName?: string | null
  /** a reversal after approval (22 Dec 2026): PENDING while it waits for approval, REVERSED once done */
  reversalStatusCode?: 'PENDING' | 'REVERSED' | null; reversalReason?: string | null; reversalRequestedBy?: string | null; reversedBy?: string | null
}
/** A lawyer we owe legal fees to (230105), with what is due to them now (18 Dec 2026) */
export type TrsLawyerDue = { code: string; name: string; due: number; waiting: number }
/** One legal fee of a lawyer's cases, what is paid to the lawyer and what is left */
export type TrsLawyerFee = {
  feeId: number; feeDate: string; feeName: string; loanNumber: string; caseNumber: string | null; chargedToCode: string
  amount: number; paidToLawyer: number; left: number
}
/** History filters; empty ones are not applied */
export type TrsPostingFilter = { typeCode?: string; statusCode?: string; amountFrom?: number; amountTo?: number; dateFrom?: string; dateTo?: string; q?: string }
export type TrsPostingSave = { typeCode: string; accountId: number; amount: number; reference: string; note: string | null; lawyerCode?: string | null; pickedApprover?: string | null }

const base = '/api/trs/transaction-posting'

export const transactionPostingApi = {
  lawyerFees: (code: string) => http.get<TrsLawyerFee[]>(`${base}/lawyers/${encodeURIComponent(code)}/fees`),
  /** History (18 Dec 2026): every transaction matching the filters, newest first */
  history: (f: TrsPostingFilter) => {
    const q = new URLSearchParams()
    for (const [k, v] of Object.entries(f)) if (v !== undefined && v !== null && v !== '') q.set(k, String(v))
    return http.get<TrsPostingRow[]>(`${base}/history?${q.toString()}`)
  },
  list: () => http.get<TrsPostingRow[]>(base),
  options: () => http.get<TrsPostingOptions>(`${base}/options`),
  create: (body: TrsPostingSave) => http.post<TrsPostingRow>(base, body),
  /** reverse a posted transaction (22 Dec 2026) */
  reverse: (id: number, reason: string, pickedApprover: string | null) => http.post<TrsPostingRow>(`${base}/${id}/reverse`, { reason, pickedApprover }),
}
