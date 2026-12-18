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
}
export type TrsPostingRow = {
  transactionId: number; transactionNo: string; typeCode: string; typeName: string; accountId: number; bankName: string; accountNo: string
  purpose: string | null; currencyCode: string; amount: number; valueDate: string; reference: string; note: string | null; statusCode: string
  createdBy: string; decidedBy: string | null; rejectReason: string | null; glTranSetId: string | null; canDecide: boolean
}
export type TrsPostingSave = { typeCode: string; accountId: number; amount: number; reference: string; note: string | null }

const base = '/api/trs/transaction-posting'

export const transactionPostingApi = {
  list: () => http.get<TrsPostingRow[]>(base),
  options: () => http.get<TrsPostingOptions>(`${base}/options`),
  create: (body: TrsPostingSave) => http.post<TrsPostingRow>(base, body),
  approve: (id: number) => http.post<TrsPostingRow>(`${base}/${id}/approve`, {}),
  reject: (id: number, reason: string) => http.post<TrsPostingRow>(`${base}/${id}/reject`, { reason }),
}
