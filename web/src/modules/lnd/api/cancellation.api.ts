// Cancel a consumer finance after delivery, goods returned (28 Dec 2026, RFP 4.F.8 / 4.G.7): asked on the finance page, approved in the Inbox
import { http } from '@/shared/api/http'
import type { RefundOptions } from '@/modules/collection/api/collection.api'

export interface CfCancelFigures {
  insuranceBack: number; downPaymentBack: number; feesKept: number; isSupplierPaid: boolean; supplierOwes: number; commissionClawedBack: number
  interestReversed: number; provisionReleased: number; papersToHandBack: number
}
export interface CfCancellation {
  cancellationId: number; statusCode: string; reasonCode: string; returnDate: string; notes: string | null; requestedBy: string; requestedAt: string
  decidedBy: string | null; decidedAt: string | null; decisionNotes: string | null; cancelledDate: string | null; supplierRefundAmount: number
  supplierRefundPaidAmount: number; glTranSetIds: string | null; fileName: string | null; mimeType: string | null; waiting: string | null
  done: CfCancelDone | null; refundedAmount: number; refundTo: string | null; refundGlTranSetId: string | null
}
export interface CfCancelDone {
  insuranceBack: number; downPaymentBack: number; feesKept: number; claimGlTranSetId: string | null; claimNote: string | null
  sources: { sourceNumber: string; date: string; amount: number; balanceAfter: number; refundedAmount: number }[]
  bookingGlTranSetId: string | null; bookingReversed?: number; interestReversed: number; lateFeeReversed: number; accrualGlTranSetId: string | null
  provisionReleased: number; provisionGlTranSetId: string | null; isSupplierPaid: boolean; commissionClawedBack: number; commissionGlTranSetId: string | null
  supplierPayments: { date: string; sourceNumber: string; amount: number; glTranSetId: string | null }[]
}
export interface CfCancelPage { canRequest: boolean; blocked: string | null; figures: CfCancelFigures | null; requests: CfCancellation[]; refund: RefundOptions | null }

export const CANCEL_REASONS: Record<string, string> = { COOLING_OFF: 'Cooling-off (within 14 days)', FAULTY: 'Faulty goods (within 30 days)', NOT_DELIVERED: 'Goods not delivered' }
// the reasons to choose (29 Dec 2026): not delivered is shown only on old requests, an active finance's goods were delivered
export const CANCEL_CHOICES = ['COOLING_OFF', 'FAULTY']

const base = (loanId: number) => `/api/lnd/loans/${loanId}/cancellation`
export const cancellationApi = {
  get: (loanId: number) => http.get<CfCancelPage>(base(loanId)),
  ask: (loanId: number, body: { reasonCode: string; returnDate: string; notes: string; payFromAccountId: number | null; customerBankAccountId: number | null; toBankName: string; toAccountNo: string }, file: File | null) => {
    const f = new FormData()
    f.append('reasonCode', body.reasonCode)
    f.append('returnDate', body.returnDate)
    if (body.notes) f.append('notes', body.notes)
    if (body.payFromAccountId) f.append('payFromAccountId', String(body.payFromAccountId))
    if (body.customerBankAccountId) f.append('customerBankAccountId', String(body.customerBankAccountId))
    if (body.toBankName) f.append('toBankName', body.toBankName)
    if (body.toAccountNo) f.append('toAccountNo', body.toAccountNo)
    if (file) f.append('file', file)
    return http.upload<CfCancelPage>(base(loanId), f)
  },
  file: (loanId: number, id: number) => http.blob(`${base(loanId)}/${id}/file`),
}
