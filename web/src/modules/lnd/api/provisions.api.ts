import { http } from '@/shared/api/http'

export type ProvisionRun = {
  runId: number; runDate: string; isMonthEnd: boolean; loansCount: number; provisionAmount: number; chargedAmount: number; releasedAmount: number
  isGlPosted: boolean; glTranSetIds: string | null; runBy: string; runAt: string
}
export type ProvisionBucket = { bucketNo: number; daysLabel: string; ratePct: number; count: number; baseAmount: number; provisionAmount: number }
export type ProvisionStage = { stageNo: number; daysLabel: string; count: number; baseAmount: number; provisionAmount: number }
export type ProvisionRow = {
  loanId: number; loanNumber: string; clientName: string; daysLate: number; oldestDueDate: string | null; stageNo: number; bucketNo: number; ratePct: number; baseAmount: number
  requiredAmount: number; previousAmount: number; changeAmount: number
}
export type WrittenOffRow = {
  loanId: number; loanNumber: string; clientName: string; writeOffDate: string | null; totalAmount: number; principalAmount: number; provisionUsedAmount: number
  boardResolutionNo: string | null; boardResolutionDate: string | null; recoveredAmount: number; reason: string; requestedBy: string; decidedBy: string | null
}
export type ProvisionPage = {
  run: ProvisionRun | null; buckets: ProvisionBucket[]; stages: ProvisionStage[]; rows: ProvisionRow[]; runs: ProvisionRun[]; writtenOff: WrittenOffRow[]
  postsToGl: boolean; today: string; cannotRunReason: string | null
}

export type LoanProvisionRow = {
  runDate: string; isMonthEnd: boolean; daysLate: number; stageNo: number; bucketNo: number; ratePct: number; baseAmount: number; requiredAmount: number; changeAmount: number
}
export type LoanProvision = { provisionAmount: number; last: LoanProvisionRow | null; history: LoanProvisionRow[] }

/** Provisions (22 Dec 2026): the month-end runs, a run now, and the written-off finances. */
export const provisionsApi = {
  get: (runId?: number | null) => http.get<ProvisionPage>(`/api/lnd/provisions${runId ? `?runId=${runId}` : ''}`),
  loan: (loanId: number) => http.get<LoanProvision>(`/api/lnd/provisions/loan/${loanId}`),
  run: () => http.post<ProvisionRun>('/api/lnd/provisions/run', {}),
}
