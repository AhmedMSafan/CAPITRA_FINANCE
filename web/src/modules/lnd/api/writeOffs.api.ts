import { http } from '@/shared/api/http'

export type WriteOffFigures = {
  daysLate: number; principalAmount: number; interestAmount: number; interestSuspenseAmount: number; lateFeeAmount: number
  lateFeeSuspenseAmount: number; chargesAmount: number; insuranceAmount: number; totalAmount: number
}

export type WriteOff = {
  writeOffId: number; statusCode: 'PENDING' | 'APPROVED' | 'REJECTED' | 'WITHDRAWN'; reason: string; figures: WriteOffFigures
  requestedBy: string; requestedAt: string; decidedBy: string | null; decidedAt: string | null; decisionNotes: string | null
  writeOffDate: string | null; glTranSetId: string | null; canApprove: boolean; approveBlockedReason: string | null; canWithdraw: boolean
  /** FRA Decree 137/2025 (22 Dec 2026): the board resolution, the credit department memo and the provision */
  boardResolutionNo: string | null; boardResolutionDate: string | null; boardDocumentId: number | null; creditMemo: string | null; provisionAmount: number
}

/** What a write-off needs, each a CF parameter switch, and a draft of the memo written from the finance. */
export type WriteOffConditions = {
  boardRequired: boolean; memoRequired: boolean; fullProvisionRequired: boolean; provisionBooked: number; provisionNeeded: number; memoDraft: string
}

export type WriteOffAsk = {
  reason: string; pickedApprover: string | null; boardResolutionNo: string | null; boardResolutionDate: string | null; boardDocumentId: number | null
  creditMemo: string | null
}

export type WriteOffsPage = {
  loanId: number; loanStatusCode: string; isWriteOffProposed: boolean; isNonAccrual: boolean; lastEodDate: string | null; today: string
  figures: WriteOffFigures; canRequest: boolean; requestBlockedReason: string | null; requests: WriteOff[]; conditions: WriteOffConditions | null
}

const api = (loanId: number) => `/api/lnd/loans/${loanId}/write-offs`

export const writeOffsApi = {
  get: (loanId: number) => http.get<WriteOffsPage>(api(loanId)),
  /** approved or rejected in the Inbox (22 Dec 2026) */
  request: (loanId: number, body: WriteOffAsk) => http.post<WriteOffsPage>(api(loanId), body)
}
