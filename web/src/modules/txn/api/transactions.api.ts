// Transactions (api/transactions, 13 Dec 2026): built-in transaction types with fixed GL entries; one user saves, another approves.
import { http } from '@/shared/api/http'

export type TxnType = { code: string; name: string; glCode: string; glName: string | null; isMoneyIn: boolean }
export type TxnAccount = {
  accountId: number; bankId: number; bankName: string; accountNo: string; purpose: string | null; currencyCode: string; balance: number
  glCode: string | null; glName: string | null
}
export type TxnOptions = {
  businessDate: string; types: TxnType[]; accounts: TxnAccount[]
  /** What is owed to the insurer now, 230803 (16 Dec 2026). */
  insurancePayable: number
}
export type TxnRow = {
  transactionId: number; transactionNo: string; typeCode: string; typeName: string; accountId: number; bankName: string; accountNo: string
  purpose: string | null; currencyCode: string; amount: number; valueDate: string; reference: string; note: string | null; statusCode: string
  createdBy: string; decidedBy: string | null; rejectReason: string | null; glTranSetId: string | null; canDecide: boolean
}
export type TxnSave = { typeCode: string; accountId: number; amount: number; reference: string; note: string | null }

const base = '/api/transactions'

export const transactionsApi = {
  list: () => http.get<TxnRow[]>(base),
  options: () => http.get<TxnOptions>(`${base}/options`),
  create: (body: TxnSave) => http.post<TxnRow>(base, body),
  approve: (id: number) => http.post<TxnRow>(`${base}/${id}/approve`, {}),
  reject: (id: number, reason: string) => http.post<TxnRow>(`${base}/${id}/reject`, { reason }),
}
